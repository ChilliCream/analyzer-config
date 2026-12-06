namespace ChilliCream.Analyzers.Tests;

public sealed partial class UsePatternVariableCodeFixProviderTests
{
    [Fact]
    public async Task FixAll_Should_NumberNames_When_NestedScopes()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object first, object second)
            {
                if ({|#0:first is Group|})
                {
                    if ({|#1:second is Group|})
                    {
                        Use(((Group)first).Count + ((Group)second).Count);
                    }
                }
            }
            """);
        var fixedSource = WithChecks(
            """
            void M(object first, object second)
            {
                if (first is Group group)
                {
                    if (second is Group group1)
                    {
                        Use(group.Count + group1.Count);
                    }
                }
            }
            """);
        var test = CreateTest(
            source,
            fixedSource,
            Diagnostic("first", "Group").WithLocation(0),
            Diagnostic("second", "Group").WithLocation(1));
        test.NumberOfFixAllIterations = 1;

        // act & assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FixAll_Should_NumberNames_When_TwoChecksInOneBlock()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object first, object second)
            {
                if ({|#0:first is Group|})
                {
                    Use(((Group)first).Count);
                }

                if ({|#1:second is Group|})
                {
                    Use(((Group)second).Count);
                }
            }
            """);
        var fixedSource = WithChecks(
            """
            void M(object first, object second)
            {
                if (first is Group group)
                {
                    Use(group.Count);
                }

                if (second is Group group1)
                {
                    Use(group1.Count);
                }
            }
            """);
        var test = CreateTest(
            source,
            fixedSource,
            Diagnostic("first", "Group").WithLocation(0),
            Diagnostic("second", "Group").WithLocation(1));
        test.NumberOfFixAllIterations = 1;

        // act & assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }
}
