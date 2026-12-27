using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace ChilliCream.CSharp.Analyzers.CodeFixes.Tests;

public sealed partial class UsePatternVariableCodeFixProviderTests
{
    [StringSyntax("C#-test")]
    private const string Checks =
        """
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Linq.Expressions;
        using System.Threading.Tasks;

        public class Item
        {
            public int Size => 1;

            public static Item operator +(Item left, Item right) => left;

            public static Item operator ++(Item item) => item;
        }

        public sealed class Group : Item
        {
            public int Count => 2;
        }

        public interface IShape
        {
            int Area { get; }
        }

        public class Circle : IShape
        {
            public int Area => 3;

            public int Radius => 1;
        }

        public class Label
        {
            public string Text => "";

            public static explicit operator Label(Item item) => new();
        }

        public enum Mode
        {
            On,
            Off
        }

        public readonly struct Point(int x)
        {
            public int X => x;
        }

        public struct Counter
        {
            public int Value;
        }

        public class ObjectType : Item
        {
            public int Depth => 0;
        }

        public interface IError
        {
            string Code { get; }
        }

        public sealed class URL : Item
        {
            public string Host => "";
        }

        public sealed class Event : Item
        {
            public int Id => 1;
        }

        public sealed class HTTPRequest : Item
        {
            public string Path => "";
        }

        public sealed class Where : Item
        {
            public int Id => 1;
        }

        public interface Inventory
        {
            int Count { get; }
        }

        public partial class Checks
        {
            public static void Use(object value) { }

            public static void Use(object first, object second) { }

            public static object Next() => new();

            public static bool Replace(object current, out object next)
            {
                next = current;

                return true;
            }

            public static void Swap(ref object value) { }

            public static bool TryGet(out object value)
            {
                value = new();

                return true;
            }
        }
        """;

    [Fact]
    public async Task Fix_Should_DeclareVariable_When_GuardReturnsEarly()
    {
        // arrange
        var source = WithChecks(
            """
            int Count(object value)
            {
                if ({|#0:value is not Group|})
                {
                    return 0;
                }

                return ((Group)value).Count;
            }
            """);
        var fixedSource = WithChecks(
            """
            int Count(object value)
            {
                if (value is not Group group)
                {
                    return 0;
                }

                return group.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_DeclareVariable_When_NegatedCheck()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if (!({|#0:value is Group|}))
                {
                    return 0;
                }
                else
                {
                    return ((Group)value).Count;
                }
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (!(value is Group group))
                {
                    return 0;
                }
                else
                {
                    return group.Count;
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_DeclareVariable_When_NegatedQualifiedName()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if ({|#0:value is not System.String|})
                {
                    return 0;
                }

                return ((string)value).Length;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (value is not System.String v)
                {
                    return 0;
                }

                return v.Length;
            }
            """);

        // act & assert
        await VerifyAsync(
            source,
            fixedSource,
            Diagnostic("value", "System.String").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_DeclareVariable_When_OneCast()
    {
        // arrange
        var source = WithChecks(
            "int M(object value) => {|#0:value is string|} ? ((string)value).Length : 0;");
        var fixedSource = WithChecks("int M(object value) => value is string v ? v.Length : 0;");

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "string").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_DeclareVariable_When_TopLevelStatement()
    {
        // arrange
        const string source =
            """
            object value = args.Length > 0 ? args[0] : 1;

            if ({|#0:value is string|})
            {
                System.Console.WriteLine(((string)value).Length);
            }
            """;
        const string fixedSource =
            """
            object value = args.Length > 0 ? args[0] : 1;

            if (value is string v)
            {
                System.Console.WriteLine(v.Length);
            }
            """;
        var test = CreateTest(source, fixedSource, Diagnostic("value", "string").WithLocation(0));
        test.TestState.OutputKind = OutputKind.ConsoleApplication;

        // act & assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Fix_Should_InsertSpace_When_CastFollowsKeyword()
    {
        // arrange
        var source = WithChecks(
            """
            object M(object value)
            {
                if ({|#0:value is string|})
                {
                    return(string)value;
                }

                return "";
            }
            """);
        var fixedSource = WithChecks(
            """
            object M(object value)
            {
                if (value is string v)
                {
                    return v;
                }

                return "";
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "string").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_InsertSpace_When_KeywordFollowsCast()
    {
        // arrange
        var source = WithChecks(
            "bool M(object value) => {|#0:value is string|} && ((string)value)is { Length: > 0 };");
        var fixedSource = WithChecks(
            "bool M(object value) => value is string v && v is { Length: > 0 };");

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "string").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_KeepComments_When_CheckAndCastHaveTrivia()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) =>
                {|#0:value is Group|} /* c */ ? /* a */ ((Group)value) /* b */ .Count : 0;
            """);
        var fixedSource = WithChecks(
            """
            int M(object value) =>
                value is Group group /* c */ ? /* a */ group /* b */ .Count : 0;
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_KeepIndentation_When_CastStartsWrappedLine()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if ({|#0:value is Group|})
                {
                    Use(
                        ((Group)value).Count,
                        ((Group)value).Size);
                }
            }
            """);
        var fixedSource = WithChecks(
            """
            void M(object value)
            {
                if (value is Group group)
                {
                    Use(
                        group.Count,
                        group.Size);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_ReplaceArgument_When_CastIsCallerArgumentExpression()
    {
        // arrange
        var source = WithChecks(
            """
            void Check(object value)
            {
                if ({|#0:value is string|})
                {
                    ArgumentException.ThrowIfNullOrEmpty((string)value);
                }
            }
            """);
        var fixedSource = WithChecks(
            """
            void Check(object value)
            {
                if (value is string v)
                {
                    ArgumentException.ThrowIfNullOrEmpty(v);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "string").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_ReplaceEveryCast_When_SeveralCasts()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) =>
                {|#0:value is Group|} ? ((Group)value).Count + ((Group)value).Size : 0;
            """);
        var fixedSource = WithChecks(
            """
            int M(object value) =>
                value is Group group ? group.Count + group.Size : 0;
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_ReplaceLaterCasts_When_Guard()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if ({|#0:value is not Group|})
                {
                    return 0;
                }

                Use(((Group)value).Size);

                return ((Group)value).Count;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (value is not Group group)
                {
                    return 0;
                }

                Use(group.Size);

                return group.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    private static CSharpCodeFixTest<
        UsePatternVariableAnalyzer,
        UsePatternVariableCodeFixProvider,
        DefaultVerifier> CreateTest(
        [StringSyntax("C#-test")] string source,
        [StringSyntax("C#-test")] string fixedSource,
        params DiagnosticResult[] expected)
    {
        var test = new CSharpCodeFixTest<
            UsePatternVariableAnalyzer,
            UsePatternVariableCodeFixProvider,
            DefaultVerifier>
        {
            ReferenceAssemblies = ReferenceAssemblies.Net.Net100,
            CompilerDiagnostics = CompilerDiagnostics.Warnings,
            DisabledDiagnostics = { "CS1591" },
            TestCode = source,
            FixedCode = fixedSource
        };
        test.ExpectedDiagnostics.AddRange(expected);

        return test;
    }

    private static DiagnosticResult Diagnostic(string variable, string type)
    {
        return new DiagnosticResult("CCA0005", DiagnosticSeverity.Info)
            .WithOptions(DiagnosticOptions.IgnoreAdditionalLocations)
            .WithArguments(variable, type);
    }

    private static Task VerifyAsync(
        [StringSyntax("C#-test")] string source,
        [StringSyntax("C#-test")] string fixedSource,
        params DiagnosticResult[] expected)
    {
        return CreateTest(source, fixedSource, expected)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    private static string WithChecks([StringSyntax("C#-test")] string members)
    {
        return
            $$"""
            {{Checks}}

            public partial class Checks
            {
            {{members}}
            }
            """;
    }
}
