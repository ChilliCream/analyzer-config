namespace ChilliCream.CSharp.Analyzers.Tests;

public sealed partial class UsePatternVariableAnalyzerTests
{
    [Fact]
    public async Task Analyze_Should_Report_When_AwaitFollowsGuard()
    {
        // arrange
        var source = WithChecks(
            """
            async Task<int> M(object value)
            {
                if ({|#0:value is not string|})
                {
                    return 0;
                }

                await Task.Yield();

                return {|#1:((string)value)|}.Length;
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_CastInConditionalTrueArm()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) => {|#0:value is string|} ? {|#1:((string)value)|}.Length : 0;
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_CastInElseOfNegatedCheck()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if (!({|#0:value is string|}))
                {
                    return 0;
                }
                else
                {
                    return {|#1:((string)value)|}.Length;
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_CastInElseOfNotCheck()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if ({|#0:value is not string|})
                {
                    return 0;
                }
                else
                {
                    return {|#1:((string)value)|}.Length;
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_CastInForIncrementor()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                for (; {|#0:value is string|}; value = {|#1:((string)value)|}.Substring(1))
                {
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_CastInThenBranch()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if ({|#0:value is string|})
                {
                    return {|#1:((string)value)|}.Length;
                }

                return 0;
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_CastRightOfAnd()
    {
        // arrange
        var source = WithChecks(
            """
            bool M(object value) => {|#0:value is string|} && {|#1:((string)value)|}.Length > 0;
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_CastRightOfOrAfterNegation()
    {
        // arrange
        var source = WithChecks(
            """
            bool M(object value) => !({|#0:value is string|}) || {|#1:((string)value)|}.Length > 0;
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_GotoRetriesBeforeCheck()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
            retry:
                value = Next();

                if ({|#0:value is not string|})
                {
                    goto retry;
                }

                Use({|#1:(string)value|});
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_NegatedNotCheckRightOfAnd()
    {
        // arrange
        var source = WithChecks(
            """
            bool M(object value)
                => !({|#0:value is not string|}) && {|#1:((string)value)|}.Length > 0;
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_NotCheckGuardsLaterStatement()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if ({|#0:value is not string|})
                {
                    return 0;
                }

                return {|#1:((string)value)|}.Length;
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_NotCheckOfNamedType()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if ({|#0:value is not IShape|})
                {
                    return 0;
                }

                return {|#1:((IShape)value)|}.Area;
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "IShape").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_SeveralCasts()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
                => {|#0:value is string|}
                    ? {|#1:((string)value)|}.Length + {|#2:((string)value)|}.Length
                    : 0;
            """);

        // act & assert
        await VerifyAsync(
            source,
            Diagnostic("value", "string")
                .WithLocation(0)
                .WithLocation(1)
                .WithLocation(2));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_WhileWritesAfterCast()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                while ({|#0:value is string|})
                {
                    Use({|#1:(string)value|});
                    value = Next();
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastInThenOfNegatedCheck()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if (!(value is string))
                {
                    return ((string)value).Length;
                }

                return 0;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastInThenOfNotCheck()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if (value is not string)
                {
                    return ((string)value).Length;
                }

                return 0;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CheckBehindConstantFalse()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) => false && value is string ? ((string)value).Length : 0;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CheckComparedWithTrue()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) => (value is string) == true ? ((string)value).Length : 0;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CheckDeclaresVariable()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if (value is string text)
                {
                    return text.Length + ((string)value).Length;
                }

                return 0;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CheckInAndPattern()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if (value is string and { Length: > 0 })
                {
                    return ((string)value).Length;
                }

                return 0;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CheckInParenthesizedPattern()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if (value is (Group))
                {
                    return ((Group)value).Count;
                }

                return 0;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CheckStoredInLocal()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                var isText = value is string;

                if (isText)
                {
                    return ((string)value).Length;
                }

                return 0;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_NotPatternCombined()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if (value is not string and not null)
                {
                    return 0;
                }

                return ((string)value).Length;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }
}
