// Copyright (c) .NET Foundation and Contributors. Licensed under the Apache License, Version 2.0. See License.txt in the project root for license information.

#if ROSLYN_5_0 && ROSLYN_TEST_5_0_OR_GREATER
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Roslynator.CSharp.CodeFixes;
using Roslynator.Testing.CSharp;
using Xunit;

namespace Roslynator.CSharp.Analysis.Tests;

public class RCS1269UseFieldKeywordTests : AbstractCSharpDiagnosticVerifier<UseFieldKeywordAnalyzer, UseFieldKeywordCodeFixProvider>
{
    public override DiagnosticDescriptor Descriptor { get; } = DiagnosticRules.UseFieldKeyword;

    public override CSharpTestOptions Options
    {
        get
        {
            return base.Options
                .WithParseOptions(base.Options.ParseOptions.WithLanguageVersion(LanguageVersion.CSharp14));
        }
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_Validation()
    {
        await VerifyDiagnosticAndFixAsync(@"
class C
{
    private int _value;

    public int [|Value|]
    {
        get => _value;
        set
        {
            if (value < 0)
                throw new System.ArgumentOutOfRangeException(nameof(value));

            _value = value;
        }
    }
}
", @"
class C
{
    public int Value
    {
        get => field;
        set
        {
            if (value < 0)
                throw new System.ArgumentOutOfRangeException(nameof(value));

            field = value;
        }
    }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_QualifiedReferencesAndComments()
    {
        await VerifyDiagnosticAndFixAsync(@"
class C
{
    // Backing storage.
    private int _value;

    public int [|Value|]
    {
        get { return this._value; }
        set
        {
            if (this._value != value)
                this._value /* retain */ = value;
        }
    }
}
", @"
class C
{
    // Backing storage.

    public int Value
    {
        get { return field; }
        set
        {
            if (field != value)
                field /* retain */ = value;
        }
    }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_Static()
    {
        await VerifyDiagnosticAndFixAsync(@"
class C
{
    private static int _value;

    public static int [|Value|]
    {
        get => C._value;
        set => _value = System.Math.Max(0, value);
    }
}
", @"
class C
{
    public static int Value
    {
        get => field;
        set => field = System.Math.Max(0, value);
    }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_ExpressionBodiedProperty()
    {
        await VerifyDiagnosticAndFixAsync(@"
class C
{
    private int _value;

    public int [|Value|] => _value + 1; // Keep this comment.
}
", @"
class C
{
    public int Value => field + 1; // Keep this comment.
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_ExpressionBodiedProperty_LazyInitialization()
    {
        await VerifyDiagnosticAndFixAsync(@"
class C
{
    private int[] _value;

    public int[] [|Value|]
        => _value ??= CreateValue();

    private static int[] CreateValue() => System.Array.Empty<int>();
}
", @"
class C
{
    public int[] Value
        => field ??= CreateValue();

    private static int[] CreateValue() => System.Array.Empty<int>();
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_InitAndMultipleDeclarators()
    {
        await VerifyDiagnosticAndFixAsync(@"
class C
{
    private int _other, _value;

    public int [|Value|]
    {
        get => _value;
        init => _value = value + 1;
    }
}
", @"
class C
{
    private int _other;

    public int Value
    {
        get => field;
        init => field = value + 1;
    }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_GenericAndEscapedIdentifier()
    {
        await VerifyDiagnosticAndFixAsync(@"
class C<T>
{
    private T @event;

    public T [|Value|]
    {
        get => @event;
        set => @event = value;
    }
}
", @"
class C<T>
{
    public T Value
    {
        get => field;
        set => field = value;
    }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_ReadOnlyPropertyWithMutation()
    {
        await VerifyDiagnosticAndFixAsync(@"
class C
{
    private int _value;

    public int [|Value|]
    {
        get => ++_value;
    }
}
", @"
class C
{
    public int Value
    {
        get => ++field;
    }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_TrailingFieldComment()
    {
        await VerifyDiagnosticAndFixAsync(@"
class C
{
    private int _value; // Keep storage comment.
    public int [|Value|]
    {
        get => _value;
        set => _value = value;
    }
}
", @"
class C
{
    // Keep storage comment.
    public int Value
    {
        get => field;
        set => field = value;
    }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_MultipleProperties()
    {
        await VerifyDiagnosticAndFixAsync(@"
class C
{
    private int _first, _second;

    public int [|First|] { get => _first; set => _first = value; }
    public int [|Second|] { get => _second; set => _second = value; }
}
", @"
class C
{
    public int First { get => field; set => field = value; }
    public int Second { get => field; set => field = value; }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_FieldBetweenMembers()
    {
        await VerifyDiagnosticAndFixAsync(@"
class C
{
    public int Other => 42;

    private int _value;

    public int [|Value|] => _value + 1;
}
", @"
class C
{
    public int Other => 42;

    public int Value => field + 1;
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_FieldAfterProperty()
    {
        await VerifyDiagnosticAndFixAsync(@"
class C
{
    public int [|Value|] => _value + 1;

    private int _value;
}
", @"
class C
{
    public int Value => field + 1;
}
");
    }

    [Theory, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    [InlineData("int Read() => _value;")]
    [InlineData("C() { _value = 1; }")]
    [InlineData("int Other => _value;")]
    [InlineData("class Nested { int Read(C c) => c._value; }")]
    [InlineData("string Name => nameof(_value);")]
    [InlineData("/// <see cref=\"_value\"/>\nvoid M() { }")]
    public async Task Test_NoDiagnostic_OutsideReference(string member)
    {
        await VerifyNoDiagnosticAsync(@"
class C
{
    private int _value;
    public int Value { get => _value; set => _value = value + 1; }
    "
            + member
            + @"
}
");
    }

    [Theory, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    [InlineData("private int _value = 1;")]
    [InlineData("private readonly int _value;")]
    [InlineData("private volatile int _value;")]
    [InlineData("public int _value;")]
    [InlineData("[System.NonSerialized] private int _value;")]
    [InlineData("private int /* storage */ _value;")]
    public async Task Test_NoDiagnostic_UnsupportedField(string declaration)
    {
        await VerifyNoDiagnosticAsync(@"
class C
{
    "
            + declaration
            + @"
    public int Value { get => _value + 1; }
}
");
    }

    [Theory, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    [InlineData("get => _value; set { System.Console.WriteLine(nameof(_value)); _value = value; }")]
    [InlineData("get { System.Func<int> read = () => _value; return read(); }")]
    [InlineData("get { int Read() => _value; return Read(); }")]
    [InlineData("get => new C()._value;")]
    [InlineData("get => this /* receiver */ ._value;")]
    public async Task Test_NoDiagnostic_UnsupportedReference(string accessors)
    {
        await VerifyNoDiagnosticAsync(@"
class C
{
    private int _value;
    public int Value { "
            + accessors
            + @" }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_NoDiagnostic_AmbiguousBackingField()
    {
        await VerifyNoDiagnosticAsync(@"
class C
{
    private int _value, _other;
    public int Value { get => _value + _other; set => _value = value; }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_NoDiagnostic_FieldKeywordCollision()
    {
        await VerifyNoDiagnosticAsync(@"
class C
{
    private int _value;
    public int field;
    public int Value { get => _value + this.field; set => _value = value; }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_NoDiagnostic_AlreadyUsesField()
    {
        await VerifyNoDiagnosticAsync(@"
class C
{
    public int Value { get => field; set => field = value + 1; }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_NoDiagnostic_Struct()
    {
        await VerifyNoDiagnosticAsync(@"
struct C
{
    private int _value;
    public int Value { get => _value; set => _value = value + 1; }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_NoDiagnostic_DifferentType()
    {
        await VerifyNoDiagnosticAsync(@"
class C
{
    private int _value;
    public long Value { get => _value; set => _value = (int)value; }
}
");
    }

    [Theory, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    [InlineData("[System.Serializable]")]
    [InlineData("[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]")]
    [InlineData("[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Auto)]")]
    public async Task Test_TypeAttribute(string attribute)
    {
        await VerifyDiagnosticAndFixAsync(attribute
            + @"
class C
{
    private int _value;
    public int [|Value|] { get => _value; set => _value = value + 1; }
}
", attribute
            + @"
class C
{
    public int Value { get => field; set => field = value + 1; }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_NoDiagnostic_ExplicitLayout()
    {
        await VerifyNoDiagnosticAsync(@"
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit)]
class C
{
    private static int _value;
    public static int Value { get => _value; set => _value = value + 1; }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_NoDiagnostic_PartialTypeInOtherDocument()
    {
        await VerifyNoDiagnosticAsync(@"
partial class C
{
    private int _value;
    public int Value { get => _value; set => _value = value + 1; }
}
", additionalFiles: new[] { @"
partial class C
{
    int Read() => _value;
}
", });
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_NoDiagnostic_PreprocessorDirective()
    {
        await VerifyNoDiagnosticAsync(@"
class C
{
    private int _value;
    public int Value
    {
        get => _value;
        set
        {
#if DEBUG
            System.Console.WriteLine(value);
#endif
            _value = value;
        }
    }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_NoDiagnostic_CSharp13()
    {
        await VerifyNoDiagnosticAsync(@"
class C
{
    private int _value;
    public int Value { get => _value; set => _value = value + 1; }
}
", options: Options.WithParseOptions(Options.ParseOptions.WithLanguageVersion(LanguageVersion.CSharp13)));
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_NoDiagnostic_DisabledReference()
    {
        await VerifyNoDiagnosticAsync(@"
class C
{
    private int _value;
    public int Value { get => _value; set => _value = value + 1; }
#if OTHER_CONFIGURATION
    int Read() => _value;
#endif
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_NoDiagnostic_SeparateAutomaticBackingField()
    {
        await VerifyNoDiagnosticAsync(@"
class C
{
    private int _value;
    public int Value { get; set => _value = value; }
}
", options: Options.AddAllowedCompilerDiagnosticId("CS9266"));
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_NoDiagnostic_AccessorDoesNotUseBackingField()
    {
        await VerifyNoDiagnosticAsync(@"
class C
{
    private int _value;
    public int Value { get => 42; set => _value = value; }
}
");
    }

    [Fact, Trait(Traits.Analyzer, DiagnosticIdentifiers.UseFieldKeyword)]
    public async Task Test_NoDiagnostic_OtherConstructedGenericType()
    {
        await VerifyNoDiagnosticAsync(@"
class C<T>
{
    private static int _value;
    public static int Value { get => _value; set => _value = value; }
    static int ReadOther() => C<int>._value;
}
");
    }
}
#endif
