namespace ChilliCream.CSharp.Analyzers.Tests;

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
    public async Task Analyze_Should_ReportNothing_When_CatchWritesBeforeCastAfterTry()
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
                    catch (InvalidOperationException)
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
    public async Task Analyze_Should_ReportNothing_When_DynamicRefArgumentAnywhere()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value, dynamic other)
            {
                if (value is string)
                {
                    Use((string)value);
                }

                other.Swap(ref value);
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
    public async Task Analyze_Should_ReportNothing_When_FilterWritesBeforeCastInCatch()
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
                    catch (InvalidOperationException) when (TryGet(out value))
                    {
                        Use((string)value);
                    }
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
    public async Task Analyze_Should_ReportNothing_When_LambdaWritesVariable()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                Action reset = () => value = Next();

                if (value is string)
                {
                    reset();
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_LocalFunctionWritesVariable()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if (value is string)
                {
                    Reset();
                    Use((string)value);
                }

                void Reset() => value = Next();
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_LoopInCatchWritesBeforeCast()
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
                    catch (InvalidOperationException)
                    {
                    retry:
                        Use((string)value);
                        value = Next();

                        goto retry;
                    }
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
    public async Task Analyze_Should_ReportNothing_When_QueryClauseWritesVariable()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if (value is string)
                {
                    _ = (from x in new[] { 1 } select value = Next()).ToList();
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_RefArgumentAnywhere()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if (value is string)
                {
                    Use((string)value);
                }

                Swap(ref value);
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

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_RefConditionalBoundToVariable()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value, object other, bool flag)
            {
                ref object alias = ref flag ? ref value : ref other;

                if (value is string)
                {
                    alias = Next();
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_RefLocalBoundToVariable()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                ref object alias = ref value;

                if (value is string)
                {
                    Use((string)value);
                }

                Use(alias);
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_RefLocalReassignedToVariable()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value, object other)
            {
                ref object alias = ref other;
                alias = ref value;

                if (value is string)
                {
                    alias = Next();
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_TypedReferenceToVariable()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                var reference = __makeref(value);

                if (value is string)
                {
                    __refvalue(reference, object) = Next();
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }
}
