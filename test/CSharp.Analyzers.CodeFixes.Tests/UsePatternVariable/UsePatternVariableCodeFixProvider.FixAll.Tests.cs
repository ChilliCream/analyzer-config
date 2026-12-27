namespace ChilliCream.CSharp.Analyzers.CodeFixes.Tests;

public sealed partial class UsePatternVariableCodeFixProviderTests
{
    [Fact]
    public async Task FixAll_Should_KeepBareName_When_OtherCheckFoldsDeclaration()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value, object other)
            {
                if ({|#0:value is not Group|})
                {
                    return 0;
                }

                var current = (Group)value;

                if ({|#1:other is Group|})
                {
                    Use(((Group)other).Count);
                }

                return current.Count;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value, object other)
            {
                if (value is not Group current)
                {
                    return 0;
                }

                if (other is Group group)
                {
                    Use(group.Count);
                }

                return current.Count;
            }
            """);
        var test = CreateTest(
            source,
            fixedSource,
            Diagnostic("value", "Group").WithLocation(0),
            Diagnostic("other", "Group").WithLocation(1));
        test.NumberOfFixAllIterations = 1;

        // act & assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FixAll_Should_KeepBareNames_When_ChecksHaveDifferentNames()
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

                if ({|#1:second is Circle|})
                {
                    Use(((Circle)second).Radius);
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

                if (second is Circle circle)
                {
                    Use(circle.Radius);
                }
            }
            """);
        var test = CreateTest(
            source,
            fixedSource,
            Diagnostic("first", "Group").WithLocation(0),
            Diagnostic("second", "Circle").WithLocation(1));
        test.NumberOfFixAllIterations = 1;

        // act & assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FixAll_Should_KeepBareNames_When_ChecksInDifferentMembers()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if ({|#0:value is Group|})
                {
                    Use(((Group)value).Count);
                }
            }

            void N(object value)
            {
                if ({|#1:value is Group|})
                {
                    Use(((Group)value).Count);
                }
            }
            """);
        var fixedSource = WithChecks(
            """
            void M(object value)
            {
                if (value is Group group)
                {
                    Use(group.Count);
                }
            }

            void N(object value)
            {
                if (value is Group group)
                {
                    Use(group.Count);
                }
            }
            """);
        var test = CreateTest(
            source,
            fixedSource,
            Diagnostic("value", "Group").WithLocation(0),
            Diagnostic("value", "Group").WithLocation(1));
        test.NumberOfFixAllIterations = 1;

        // act & assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FixAll_Should_NumberEveryName_When_NestedChecksShareName()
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
        var batchFixedSource = WithChecks(
            """
            void M(object first, object second)
            {
                if (first is Group group1)
                {
                    if (second is Group group2)
                    {
                        Use(group1.Count + group2.Count);
                    }
                }
            }
            """);
        var test = CreateTest(
            source,
            fixedSource,
            Diagnostic("first", "Group").WithLocation(0),
            Diagnostic("second", "Group").WithLocation(1));
        test.BatchFixedCode = batchFixedSource;
        test.NumberOfFixAllIterations = 1;

        // act & assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FixAll_Should_NumberEveryName_When_ShadowedDeclarationDoesNotFold()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value, object other)
            {
                if ({|#0:value is not Group|})
                {
                    return 0;
                }

                var current = (Group)value;
                Func<object, int> count = current => ((Group)value).Count;

                if ({|#1:other is Group|})
                {
                    Use(((Group)other).Count);
                }

                return current.Count + count(other);
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value, object other)
            {
                if (value is not Group group)
                {
                    return 0;
                }

                var current = group;
                Func<object, int> count = current => group.Count;

                if (other is Group group1)
                {
                    Use(group1.Count);
                }

                return current.Count + count(other);
            }
            """);
        var batchFixedSource = WithChecks(
            """
            int M(object value, object other)
            {
                if (value is not Group group1)
                {
                    return 0;
                }

                var current = group1;
                Func<object, int> count = current => group1.Count;

                if (other is Group group2)
                {
                    Use(group2.Count);
                }

                return current.Count + count(other);
            }
            """);
        var test = CreateTest(
            source,
            fixedSource,
            Diagnostic("value", "Group").WithLocation(0),
            Diagnostic("other", "Group").WithLocation(1));
        test.BatchFixedCode = batchFixedSource;
        test.NumberOfFixAllIterations = 1;

        // act & assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FixAll_Should_NumberEveryName_When_TwoChecksInOneBlockShareName()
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
        var batchFixedSource = WithChecks(
            """
            void M(object first, object second)
            {
                if (first is Group group1)
                {
                    Use(group1.Count);
                }

                if (second is Group group2)
                {
                    Use(group2.Count);
                }
            }
            """);
        var test = CreateTest(
            source,
            fixedSource,
            Diagnostic("first", "Group").WithLocation(0),
            Diagnostic("second", "Group").WithLocation(1));
        test.BatchFixedCode = batchFixedSource;
        test.NumberOfFixAllIterations = 1;

        // act & assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }
}
