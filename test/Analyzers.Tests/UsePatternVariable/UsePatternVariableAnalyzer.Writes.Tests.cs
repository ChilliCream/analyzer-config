namespace ChilliCream.Analyzers.Tests;

public sealed partial class UsePatternVariableAnalyzerTests
{
    [Fact]
    public async Task Analyze_Should_Report_When_CastInConditionalArgumentAfterOutArgument()
    {
        // arrange
        var source = WithChecks(
            """
            static bool Fill(out object result, int count)
            {
                result = count;

                return true;
            }

            void M(object value, bool flag)
            {
                if ({|#0:value is string|})
                {
                    Fill(out value, flag ? {|#1:((string)value)|}.Length : 0);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_OutArgumentFollowsCastInCall()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if ({|#0:value is string|})
                {
                    Replace({|#1:(string)value|}, out value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_WriteFollowsCast()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if ({|#0:value is string|})
                {
                    value = {|#1:((string)value)|}.Trim();
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_WriteInBranchThatSkipsCast()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value, bool flag)
            {
                if ({|#0:value is string|})
                {
                    if (flag)
                    {
                        value = Next();

                        return;
                    }

                    Use({|#1:(string)value|});
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_AssignmentBeforeCast()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if (value is string)
                {
                    value = Next();
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_AssignmentEarlierInCall()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if (value is string)
                {
                    Use(value = Next(), (string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_AssignmentWithCoalesceBeforeCast()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value, object? other)
            {
                if (value is string)
                {
                    value = other ?? Next();
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CoalesceAssignmentBeforeCast()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object? value)
            {
                if (value is string)
                {
                    value ??= Next();
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CompoundAssignmentBeforeCast()
    {
        // arrange
        var source = WithChecks(
            """
            void M(Item value, Item other)
            {
                if (value is Group)
                {
                    value += other;
                    Use((Group)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_DeconstructionBeforeCast()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if (value is string)
                {
                    (value, _) = (Next(), 0);
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_DeconstructionWithCoalesceBeforeCast()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value, object? other)
            {
                if (value is string)
                {
                    (value, _) = (other ?? Next(), 0);
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_DynamicOutArgumentBeforeCast()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value, dynamic other)
            {
                if (value is string)
                {
                    Replace(other, out value);
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_DynamicSuppressedOutArgumentBeforeCast()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object? value, dynamic other)
            {
                if (value is string)
                {
                    Replace(other, out value!);
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_FinallyWritesBeforeCast()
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
                        Use(1);
                    }
                    finally
                    {
                        value = Next();
                    }

                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_IncrementBeforeCast()
    {
        // arrange
        var source = WithChecks(
            """
            void M(Item value)
            {
                if (value is Group)
                {
                    value++;
                    Use((Group)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_OutArgumentBeforeCast()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if (value is string)
                {
                    TryGet(out value);
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_OutArgumentBeforeConditionalArgument()
    {
        // arrange
        var source = WithChecks(
            """
            static bool Fill(out object result, int count)
            {
                result = count;

                return true;
            }

            void M(object value, bool flag)
            {
                if (value is string)
                {
                    Fill(out value, flag ? 1 : 2);
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_RefArgumentBeforeCast()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if (value is string)
                {
                    Swap(ref value);
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }
}
