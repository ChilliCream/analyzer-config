namespace ChilliCream.CSharp.Analyzers.Tests;

public sealed partial class UsePatternVariableAnalyzerTests
{
    [Fact]
    public async Task Analyze_Should_Report_When_CatchVariable()
    {
        // arrange
        var source = WithChecks(
            """
            void M()
            {
                try
                {
                    Use(1);
                }
                catch (Exception exception)
                {
                    if ({|#0:exception is ArgumentException|})
                    {
                        Use({|#1:((ArgumentException)exception)|}.ParamName ?? "");
                    }
                }
            }
            """);

        // act & assert
        await VerifyAsync(
            source,
            Diagnostic("exception", "ArgumentException")
                .WithLocation(0)
                .WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_ForeachVariable()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object[] values)
            {
                foreach (var value in values)
                {
                    if ({|#0:value is string|})
                    {
                        Use({|#1:(string)value|});
                    }
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_Local()
    {
        // arrange
        var source = WithChecks(
            """
            int M()
            {
                object value = Next();

                return {|#0:value is string|} ? {|#1:((string)value)|}.Length : 0;
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_OutVariable()
    {
        // arrange
        var source = WithChecks(
            """
            void M()
            {
                if (TryGet(out var value) && {|#0:value is string|})
                {
                    Use({|#1:(string)value|});
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_PatternVariable()
    {
        // arrange
        var source = WithChecks(
            """
            void M()
            {
                if (Next() is var value && {|#0:value is string|})
                {
                    Use({|#1:(string)value|});
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_ConstLocal()
    {
        // arrange
        var source = WithChecks(
            """
            int M()
            {
                const string value = "text";

                return value is string ? ((string)value).Length : 0;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_Field()
    {
        // arrange
        var source = WithChecks(
            """
            private object _value = new();

            int M() => _value is string ? ((string)_value).Length : 0;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_InParameter()
    {
        // arrange
        var source = WithChecks(
            """
            int M(in object value) => value is string ? ((string)value).Length : 0;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_MethodCall()
    {
        // arrange
        var source = WithChecks("int M() => Next() is string ? ((string)Next()).Length : 0;");

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_OutParameter()
    {
        // arrange
        var source = WithChecks(
            """
            int M(out object value)
            {
                value = Next();

                return value is string ? ((string)value).Length : 0;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_PrimaryConstructorParameter()
    {
        // arrange
        const string source =
            """
            public class Holder(object value)
            {
                public int M() => value is string ? ((string)value).Length : 0;
            }
            """;

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_Property()
    {
        // arrange
        var source = WithChecks(
            """
            object Value => Next();

            int M() => Value is string ? ((string)Value).Length : 0;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_RefLocal()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object[] values)
            {
                ref object value = ref values[0];

                return value is string ? ((string)value).Length : 0;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_RefParameter()
    {
        // arrange
        var source = WithChecks(
            """
            int M(ref object value) => value is string ? ((string)value).Length : 0;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_ThisField()
    {
        // arrange
        var source = WithChecks(
            """
            private object _value = new();

            int M() => this._value is string ? ((string)this._value).Length : 0;
            """);

        // act & assert
        await VerifyAsync(source);
    }
}
