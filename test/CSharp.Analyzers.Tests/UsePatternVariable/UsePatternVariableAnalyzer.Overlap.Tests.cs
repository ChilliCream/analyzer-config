using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;

namespace ChilliCream.CSharp.Analyzers.Tests;

public sealed partial class UsePatternVariableAnalyzerTests
{
    [Fact]
    public async Task Analyze_Should_ReportLaterCheck_When_CastProvenByTwoChecks()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if (value is not string)
                {
                    return;
                }

                if ({|#1:value is string|})
                {
                    Use({|#2:(string)value|});
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(1).WithLocation(2));
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastInExpressionTreeAndTypeUnresolved()
    {
        // arrange
        var source = WithChecks(
            """
            IQueryable<object> M(IQueryable<object> items, object value)
            {
                if (value is Group)
                {
                    return items.Where(item => ((Group)value).Count > 0);
                }

                return items;
            }
            """);

        // act & assert
        await VerifyWithAmbiguousLambdaExpressionAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastInExpressionTreeWithCheckOutside()
    {
        // arrange
        var source = WithChecks(
            """
            IQueryable<object> M(IQueryable<object> items, object value)
            {
                if (value is Group)
                {
                    return items.Where(item => ((Group)value).Count > 0);
                }

                return items;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CheckInExpressionTree()
    {
        // arrange
        var source = WithChecks(
            """
            bool M(IQueryable<object> items)
                => items.Any(item => item is Group && ((Group)item).Count > 0);
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CheckInExpressionTreeAndTypeUnresolved()
    {
        // arrange
        var source = WithChecks(
            """
            bool M(IQueryable<object> items)
                => items.Any(item => item is Group && ((Group)item).Count > 0);
            """);

        // act & assert
        await VerifyWithAmbiguousLambdaExpressionAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CheckInQueryOverQueryable()
    {
        // arrange
        var source = WithChecks(
            """
            IQueryable<object> M(IQueryable<object> items)
                => from item in items
                    where item is Group && ((Group)item).Count > 0
                    select item;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_GuardCastIsIde0020Initializer()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if (value is not string)
                {
                    return;
                }

                if (value is string)
                {
                    var text = (string)value;
                    Use(text);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_GuardCastIsIde0020InitializerInsideTry()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if (value is not string)
                {
                    return;
                }

                if (value is string)
                {
                    try
                    {
                        var text = (string)value;
                        Use(text);
                    }
                    finally
                    {
                        Use(1);
                    }
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_Ide0020Shape()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if (value is string)
                {
                    var text = (string)value;
                    Use(text);
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_Ide0020ShapeInsideTry()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if (value is string)
                {
                    try
                    {
                        var text = (string)value;
                        Use(text);
                        Use((string)value);
                    }
                    finally
                    {
                        Use(1);
                    }
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    private static async Task VerifyWithAmbiguousLambdaExpressionAsync(
        [StringSyntax("C#-test")] string source)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var references = await ReferenceAssemblies.Net.Net100.ResolveAsync(
            LanguageNames.CSharp,
            cancellationToken);
        var duplicate = CSharpCompilation.Create(
            "AmbiguousLambdaExpression",
            [
                CSharpSyntaxTree.ParseText(
                    """
                    namespace System.Linq.Expressions
                    {
                        public class LambdaExpression { }
                    }
                    """,
                    cancellationToken: cancellationToken)
            ],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        await using var stream = new MemoryStream();
        var result = duplicate.Emit(stream, cancellationToken: cancellationToken);

        Assert.True(result.Success);

        var test = CreateTest(source);
        test.TestState.AdditionalReferences.Add(
            MetadataReference.CreateFromImage(stream.ToArray()));

        await test.RunAsync(cancellationToken);
    }
}
