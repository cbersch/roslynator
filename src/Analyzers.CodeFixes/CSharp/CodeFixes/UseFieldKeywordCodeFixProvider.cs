// Copyright (c) .NET Foundation and Contributors. Licensed under the Apache License, Version 2.0. See License.txt in the project root for license information.

using System.Collections.Immutable;
using System.Composition;
#if ROSLYN_5_0
using System.Linq;
using System.Threading;
#endif
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Roslynator.CodeFixes;
using Roslynator.CSharp.Analysis;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Roslynator.CSharp.CodeFixes;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UseFieldKeywordCodeFixProvider))]
[Shared]
public sealed class UseFieldKeywordCodeFixProvider : BaseCodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds
        => ImmutableArray.Create(DiagnosticIdentifiers.UseFieldKeyword);

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        SyntaxNode root = await context.GetSyntaxRootAsync().ConfigureAwait(false);

        if (!TryFindFirstAncestorOrSelf(root, context.Span, out PropertyDeclarationSyntax property))
            return;

#if ROSLYN_5_0
        SemanticModel semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);

        if (!UseFieldKeywordAnalyzer.TryGetBackingField(property, semanticModel, context.CancellationToken, out IFieldSymbol field))
            return;

        Diagnostic diagnostic = context.Diagnostics[0];

        context.RegisterCodeFix(
            CodeAction.Create(
                "Use field keyword",
                ct => RefactorAsync(context.Document, property, field, ct),
                GetEquivalenceKey(diagnostic)),
            diagnostic);
#endif
    }

#if ROSLYN_5_0
    private static async Task<Document> RefactorAsync(
        Document document,
        PropertyDeclarationSyntax property,
        IFieldSymbol field,
        CancellationToken cancellationToken)
    {
        SemanticModel semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);

        var variable = (VariableDeclaratorSyntax)field.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken);
        var declaration = (FieldDeclarationSyntax)variable.Parent.Parent;
        int variableIndex = declaration.Declaration.Variables.IndexOf(variable);

        ExpressionSyntax[] references = property.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(f => SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(f, cancellationToken).Symbol, field))
            .Select(f => (f.Parent is MemberAccessExpressionSyntax memberAccess && memberAccess.Name == f)
                ? (ExpressionSyntax)memberAccess
                : f)
            .ToArray();

        PropertyDeclarationSyntax newProperty = property.ReplaceNodes(
            references,
            (original, _) => FieldExpression().WithTriviaFrom(original));

        SyntaxNode root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);

        root = root.TrackNodes(property, declaration);
        root = root.ReplaceNode(root.GetCurrentNode(property), newProperty.WithFormatterAnnotation());
        declaration = root.GetCurrentNode(declaration);

        if (declaration.Declaration.Variables.Count == 1)
        {
            var containingType = (TypeDeclarationSyntax)declaration.Parent;
            root = root.ReplaceNode(containingType, SyntaxRefactorings.RemoveMember(containingType, declaration));
        }
        else
        {
            VariableDeclaratorSyntax currentVariable = declaration.Declaration.Variables[variableIndex];
            root = root.ReplaceNode(declaration, declaration.RemoveNode(currentVariable, SyntaxRemoveOptions.KeepExteriorTrivia).WithFormatterAnnotation());
        }

        return document.WithSyntaxRoot(root);
    }
#endif
}
