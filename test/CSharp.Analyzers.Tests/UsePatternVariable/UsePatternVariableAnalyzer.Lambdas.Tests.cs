using Microsoft.CodeAnalysis;

namespace ChilliCream.CSharp.Analyzers.Tests;

public sealed partial class UsePatternVariableAnalyzerTests
{
    [Fact]
    public async Task Analyze_Should_Report_When_CastAfterForeachLoop()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value, object[] values)
            {
                if ({|#0:value is not string|})
                {
                    return;
                }

                foreach (var item in values)
                {
                    Use(item);
                }

                Use({|#1:(string)value|});
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_CastAfterTryCatchThatNeverWrites()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if ({|#0:value is string|})
                {
                    try
                    {
                        Use(1);
                    }
                    catch (InvalidOperationException)
                    {
                        Use(2);
                    }

                    Use({|#1:(string)value|});
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_CastInCatchAndTryNeverWrites()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if ({|#0:value is string|})
                {
                    try
                    {
                        Use(1);
                    }
                    catch (InvalidOperationException)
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
    public async Task Analyze_Should_Report_When_CastInFinallyAndTryNeverWrites()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if ({|#0:value is string|})
                {
                    try
                    {
                        Use(1);
                    }
                    finally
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
    public async Task Analyze_Should_Report_When_CastInLambdaAndVariableNeverWritten()
    {
        // arrange
        var source = WithChecks(
            """
            Func<int> M(object value)
            {
                if ({|#0:value is string|})
                {
                    return () => {|#1:((string)value)|}.Length;
                }

                return () => 0;
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_CheckAndCastInLambdaBody()
    {
        // arrange
        var source = WithChecks(
            """
            Func<object, int> M()
                => value => {|#0:value is string|} ? {|#1:((string)value)|}.Length : 0;
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_CheckAndCastInLocalFunction()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                return Length(value);

                static int Length(object item)
                    => {|#0:item is string|} ? {|#1:((string)item)|}.Length : 0;
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("item", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_ForeachVariableCapturedPerIteration()
    {
        // arrange
        var source = WithChecks(
            """
            List<Func<int>> M(object[] values)
            {
                var lengths = new List<Func<int>>();

                foreach (var value in values)
                {
                    if ({|#0:value is string|})
                    {
                        lengths.Add(() => {|#1:((string)value)|}.Length);
                    }
                }

                return lengths;
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_GotoReentersDeclaringBlock()
    {
        // arrange
        var source = WithChecks(
            """
            Func<int> M(bool flag)
            {
                Func<int> length = () => 0;

            retry:
                {
                    object value = Next();

                    if ({|#0:value is string|})
                    {
                        length = () => {|#1:((string)value)|}.Length;
                    }
                }

                if (flag)
                {
                    flag = false;
                    goto retry;
                }

                return length;
            }
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_LambdaParameterWrittenBeforeCheck()
    {
        // arrange
        var source = WithChecks(
            """
            Func<object, int> M()
                => value =>
                {
                    value = Next();

                    if ({|#0:value is string|})
                    {
                        return {|#1:((string)value)|}.Length;
                    }

                    return 0;
                };
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "string").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_AsyncLambdaCheckAndGotoRedeclaresVariable()
    {
        // arrange
        var source = WithChecks(
            """
            async Task<int> M()
            {
                var first = true;
                var pending = Task.FromResult(0);

            retry:
                object value = Next();
                Func<Task<int>> length = async () =>
                {
                    if (value is string)
                    {
                        await Task.Yield();

                        return ((string)value).Length;
                    }

                    return 0;
                };

                if (first)
                {
                    pending = length();
                    first = false;
                    goto retry;
                }

                return await pending;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastInCatchAndCheckNotHeldAtTry()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value, bool flag)
            {
                if (flag && value is not string)
                {
                    return;
                }

                try
                {
                    Use(1);
                }
                catch (InvalidOperationException)
                {
                    Use((string)value);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastInCatchAndTryWrites()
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
                        value = Next();
                    }
                    catch (InvalidOperationException)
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
    public async Task Analyze_Should_ReportNothing_When_CastInLambdaAndVariableWrittenLater()
    {
        // arrange
        var source = WithChecks(
            """
            Func<int> M(object value)
            {
                Func<int> length = () => 0;

                if (value is string)
                {
                    length = () => ((string)value).Length;
                }

                value = Next();

                return length;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastInLocalFunction()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if (value is string)
                {
                    return Length();
                }

                return 0;

                int Length() => ((string)value).Length;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastInQueryClause()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value, int[] items)
            {
                if (value is string)
                {
                    var texts = from item in items select (string)value;
                    value = Next();
                    Use(texts.ToList());
                }
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CheckInLambdaAndCapturedVariableWritten()
    {
        // arrange
        var source = WithChecks(
            """
            Func<int> M(object value)
            {
                Func<int> length = () => value is string ? ((string)value).Length : 0;
                value = Next();

                return length;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_GotoCaseRedeclaresCapturedVariable()
    {
        // arrange
        var source = WithChecks(
            """
            int M(int mode)
            {
                Func<int> length = () => 0;

                switch (mode)
                {
                    case 0:
                        object value = Next();

                        if (value is string)
                        {
                            length = () => ((string)value).Length;
                        }

                        goto case 1;

                    case 1:
                        if (mode == 0)
                        {
                            mode = 1;
                            goto case 0;
                        }

                        break;
                }

                return length();
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_GotoDefaultRedeclaresCapturedVariable()
    {
        // arrange
        var source = WithChecks(
            """
            int M(int mode)
            {
                Func<int> length = () => 0;

                switch (mode)
                {
                    default:
                        object value = Next();

                        if (value is string)
                        {
                            length = () => ((string)value).Length;
                        }

                        if (mode == 0)
                        {
                            mode = 1;
                            goto default;
                        }

                        break;
                }

                return length();
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_GotoRedeclaresCapturedVariable()
    {
        // arrange
        var source = WithChecks(
            """
            int M()
            {
                Func<int> length = () => 0;
                var first = true;

            retry:
                object value = Next();

                if (value is string)
                {
                    if (first)
                    {
                        length = () => ((string)value).Length;
                    }
                }

                if (first)
                {
                    first = false;
                    goto retry;
                }

                return length();
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_GotoSwitchLabelRedeclaresCapturedVariable()
    {
        // arrange
        var source = WithChecks(
            """
            int M(int mode)
            {
                Func<int> length = () => 0;

                switch (mode)
                {
                    case 0:
                    again:
                        object value = Next();

                        if (value is string)
                        {
                            length = () => ((string)value).Length;
                        }

                        if (mode == 0)
                        {
                            mode = 1;
                            goto again;
                        }

                        break;
                }

                return length();
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_TopLevelGotoRedeclaresCapturedVariable()
    {
        // arrange
        const string source =
            """
            using System;

            Func<int> length = () => 0;
            var first = true;

            retry:
            object value = Next();

            if (value is string)
            {
                length = () => ((string)value).Length;
            }

            if (first)
            {
                first = false;
                goto retry;
            }

            Console.WriteLine(length());

            static object Next() => new();
            """;

        var test = CreateTest(source);
        test.TestState.OutputKind = OutputKind.ConsoleApplication;

        // act & assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }
}
