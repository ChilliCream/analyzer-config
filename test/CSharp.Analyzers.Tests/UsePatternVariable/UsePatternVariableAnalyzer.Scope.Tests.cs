namespace ChilliCream.CSharp.Analyzers.Tests;

public sealed partial class UsePatternVariableAnalyzerTests
{
    [Fact]
    public async Task Analyze_Should_Report_When_CastInNestedBlockAfterGuard()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value, bool flag)
            {
                if ({|#0:value is not string|})
                {
                    return;
                }

                if (flag)
                {
                    Use({|#1:(string)value|});
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_FieldInitializer()
    {
        // arrange
        var source = WithChecks(
            """
            static readonly bool s_hasText =
                Next() is var item && {|#0:item is string|} && {|#1:((string)item)|}.Length > 0;
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("item", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_GuardInSwitchSection()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value, int mode)
            {
                switch (mode)
                {
                    case 1:
                        if ({|#0:value is not string|})
                        {
                            return 0;
                        }

                        return {|#1:((string)value)|}.Length;
                    default:
                        return 0;
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastAfterDoLoop()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                do
                {
                    value = Next();
                }
                while (value is not string);

                Use((string)value);
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastAfterForLoop()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                for (; value is not string;)
                {
                    value = Next();
                }

                Use((string)value);
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastAfterSwitchExpression()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value, int mode)
                => (mode switch
                {
                    1 when value is string => 1,
                    _ => throw new InvalidOperationException()
                }) + ((string)value).Length;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastAfterWhileLoop()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                while (value is not string)
                {
                    value = Next();
                }

                Use((string)value);
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastInDoBodyBeforeCheck()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                do
                {
                    Use((string)value);
                }
                while (value is string);
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CheckInCaseWhenClause()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value, int mode)
            {
                switch (mode)
                {
                    case 1 when value is string:
                        return ((string)value).Length;
                    default:
                        return 0;
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CheckInCatchFilter()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                try
                {
                    return 0;
                }
                catch (InvalidOperationException) when (value is string)
                {
                    return ((string)value).Length;
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CheckInConstructorInitializer()
    {
        // arrange
        const string source =
            """
            public class Base
            {
                public Base(int size)
                {
                }
            }

            public class Derived : Base
            {
                public Derived(object value)
                    : base(value is string ? ((string)value).Length : 0)
                {
                }
            }
            """;

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_GuardIsElseIf()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value, bool flag)
            {
                if (flag)
                {
                    return;
                }
                else if (value is not string)
                {
                    return;
                }

                Use((string)value);
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }
}
