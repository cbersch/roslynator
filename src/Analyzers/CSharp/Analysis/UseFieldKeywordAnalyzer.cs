// Copyright (c) .NET Foundation and Contributors. Licensed under the Apache License, Version 2.0. See License.txt in the project root for license information.

using System.Collections.Immutable;
#if ROSLYN_5_0
using System.Linq;
using System.Threading;
#endif
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Roslynator.CSharp.Analysis;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UseFieldKeywordAnalyzer : BaseDiagnosticAnalyzer
{
    private static ImmutableArray<DiagnosticDescriptor> _supportedDiagnostics;

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics
    {
        get
        {
            if (_supportedDiagnostics.IsDefault)
                Immutable.InterlockedInitialize(ref _supportedDiagnostics, DiagnosticRules.UseFieldKeyword);

            return _supportedDiagnostics;
        }
    }

#if ROSLYN_5_0
    public override void Initialize(AnalysisContext context)
    {
        base.Initialize(context);

        context.RegisterSyntaxNodeAction(
            c =>
            {
                if (DiagnosticRules.UseFieldKeyword.IsEffective(c)
                    && TryGetBackingField((PropertyDeclarationSyntax)c.Node, c.SemanticModel, c.CancellationToken, out _))
                {
                    DiagnosticHelpers.ReportDiagnostic(c, DiagnosticRules.UseFieldKeyword, ((PropertyDeclarationSyntax)c.Node).Identifier);
                }
            },
            SyntaxKind.PropertyDeclaration);
    }

    internal static bool TryGetBackingField(
        PropertyDeclarationSyntax property,
        SemanticModel semanticModel,
        CancellationToken cancellationToken,
        out IFieldSymbol backingField)
    {
        backingField = null;

        if (((CSharpParseOptions)property.SyntaxTree.Options).LanguageVersion < LanguageVersion.CSharp14
            || property.ContainsDiagnostics
            || property.ContainsDirectives
            || property.Initializer is not null
            || property.AccessorList?.Accessors.Any(f => f.Body is null && f.ExpressionBody is null) == true
            || property.DescendantTokens().Any(f => f.IsKind(SyntaxKind.FieldKeyword)
                || (f.IsKind(SyntaxKind.IdentifierToken) && f.Text == "field")))
        {
            return false;
        }

        IPropertySymbol propertySymbol = semanticModel.GetDeclaredSymbol(property, cancellationToken);

        if (propertySymbol is null
            || propertySymbol.RefKind != RefKind.None
            || propertySymbol.IsAbstract
            || propertySymbol.ContainingType.TypeKind != TypeKind.Class
            || propertySymbol.ContainingType.IsRecord
            || SymbolUtility.HasStructLayoutAttributeWithExplicitKind(propertySymbol.ContainingType))
        {
            return false;
        }

        foreach (IdentifierNameSyntax name in property.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!IsInBody(name, property)
                || semanticModel.GetSymbolInfo(name, cancellationToken).Symbol is not IFieldSymbol field
                || field.DeclaredAccessibility != Accessibility.Private
                || !SymbolEqualityComparer.Default.Equals(field.ContainingType, propertySymbol.ContainingType)
                || !SymbolEqualityComparer.IncludeNullability.Equals(field.Type, propertySymbol.Type))
            {
                continue;
            }

            if (backingField is not null
                && !SymbolEqualityComparer.Default.Equals(backingField, field))
            {
                return false;
            }

            backingField = field;
        }

        if (backingField is null
            || backingField.IsStatic != propertySymbol.IsStatic
            || backingField.IsConst
            || backingField.IsReadOnly
            || backingField.IsVolatile
            || backingField.IsFixedSizeBuffer
            || backingField.RefKind != RefKind.None
            || backingField.DeclaringSyntaxReferences.Length != 1
            || backingField.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken) is not VariableDeclaratorSyntax variable
            || variable.SyntaxTree != property.SyntaxTree
            || variable.Initializer is not null
            || variable.Parent?.Parent is not FieldDeclarationSyntax declaration
            || declaration.AttributeLists.Any()
            || declaration.ContainsDirectives
            || declaration.ContainsDiagnostics
            || declaration.WithoutTrivia().DescendantTrivia().Any(f => !f.IsWhitespaceOrEndOfLineTrivia()))
        {
            return false;
        }

        IFieldSymbol candidate = backingField;

        if (property.AccessorList?.Accessors.Any(accessor => !accessor.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Any(name => SymbolEqualityComparer.Default.Equals(
                semanticModel.GetSymbolInfo(name, cancellationToken).Symbol,
                candidate))) == true)
        {
            return false;
        }

        // Search all partial declarations, including nested types and documentation references.
        foreach (SyntaxReference reference in propertySymbol.ContainingType.DeclaringSyntaxReferences)
        {
            SyntaxNode type = reference.GetSyntax(cancellationToken);

            if (type.SyntaxTree != semanticModel.SyntaxTree
                || type.ContainsDirectives)
            {
                return false;
            }

            foreach (IdentifierNameSyntax name in type.DescendantNodes(descendIntoTrivia: true).OfType<IdentifierNameSyntax>())
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (name.Identifier.ValueText != backingField.Name)
                    continue;

                SymbolInfo symbolInfo = semanticModel.GetSymbolInfo(name, cancellationToken);

                if (symbolInfo.Symbol is null
                    || symbolInfo.CandidateSymbols.Any(f => SymbolEqualityComparer.Default.Equals(f.OriginalDefinition, candidate.OriginalDefinition)))
                {
                    return false;
                }

                if (!SymbolEqualityComparer.Default.Equals(symbolInfo.Symbol.OriginalDefinition, candidate.OriginalDefinition))
                    continue;

                if (name.SyntaxTree != property.SyntaxTree
                    || !IsInBody(name, property)
                    || !IsSupportedReference(name, backingField, semanticModel, cancellationToken))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsInBody(SyntaxNode node, PropertyDeclarationSyntax property)
    {
        if (property.ExpressionBody?.Span.Contains(node.Span) == true)
            return true;

        return property.AccessorList?.Accessors.Any(f =>
            f.Body?.Span.Contains(node.Span) == true
                || f.ExpressionBody?.Span.Contains(node.Span) == true) == true;
    }

    private static bool IsSupportedReference(
        IdentifierNameSyntax name,
        IFieldSymbol field,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (SyntaxNode ancestor in name.Ancestors())
        {
            if (ancestor is AnonymousFunctionExpressionSyntax
                || ancestor is LocalFunctionStatementSyntax
                || (ancestor is InvocationExpressionSyntax invocation
                    && invocation.Expression is IdentifierNameSyntax identifier
                    && identifier.Identifier.Text == "nameof"))
            {
                return false;
            }

            if (ancestor is PropertyDeclarationSyntax)
                break;
        }

        if (name.Parent is MemberBindingExpressionSyntax)
            return false;

        if (name.Parent is MemberAccessExpressionSyntax memberAccess
            && memberAccess.Name == name)
        {
            if (memberAccess.WithoutTrivia().DescendantTrivia().Any(f => !f.IsWhitespaceOrEndOfLineTrivia()))
                return false;

            return (!field.IsStatic && memberAccess.Expression is ThisExpressionSyntax)
                || (field.IsStatic
                    && SymbolEqualityComparer.Default.Equals(
                        semanticModel.GetSymbolInfo(memberAccess.Expression, cancellationToken).Symbol,
                        field.ContainingType));
        }

        return true;
    }
#endif
}
