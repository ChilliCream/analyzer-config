using Microsoft.CodeAnalysis;

namespace ChilliCream.CSharp.Analyzers.CodeFixes.Tests;

public sealed partial class UsePatternVariableCodeFixProviderTests
{
    [Fact]
    public async Task Fix_Should_FoldDeclaration_When_GotoRunsIfAgainWithoutCapture()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                var round = 0;

            again:
                if ({|#0:value is Group|})
                {
                    Use(1);
                    var current = (Group)value;
                    Use(current.Count);
                }

                if (++round < 3)
                {
                    goto again;
                }
            }
            """);
        var fixedSource = WithChecks(
            """
            void M(object value)
            {
                var round = 0;

            again:
                if (value is Group current)
                {
                    Use(1);
                    Use(current.Count);
                }

                if (++round < 3)
                {
                    goto again;
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_FoldDeclaration_When_GuardThenDeclaration()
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

                var current = (Group)value;

                return current.Count;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (value is not Group current)
                {
                    return 0;
                }

                return current.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_FoldDeclaration_When_InElseOfNegatedCheck()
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
                else
                {
                    Use(1);
                    var current = (Group)value;

                    return current.Count;
                }
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (value is not Group current)
                {
                    return 0;
                }
                else
                {
                    Use(1);

                    return current.Count;
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_FoldDeclaration_When_InSwitchSection()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value, int mode)
            {
                switch (mode)
                {
                    case 1:
                        if ({|#0:value is not Group|})
                        {
                            return 0;
                        }

                        var current = (Group)value;

                        return current.Count;
                    default:
                        return 0;
                }
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value, int mode)
            {
                switch (mode)
                {
                    case 1:
                        if (value is not Group current)
                        {
                            return 0;
                        }

                        return current.Count;
                    default:
                        return 0;
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_FoldDeclaration_When_LambdaCapturesLocalWithoutJump()
    {
        // arrange
        var source = WithChecks(
            """
            List<Func<int>> M(object value)
            {
                var counts = new List<Func<int>>();

                if ({|#0:value is Group|})
                {
                    Use(1);
                    var current = (Group)value;
                    counts.Add(() => current.Count);
                }

                return counts;
            }
            """);
        var fixedSource = WithChecks(
            """
            List<Func<int>> M(object value)
            {
                var counts = new List<Func<int>>();

                if (value is Group current)
                {
                    Use(1);
                    counts.Add(() => current.Count);
                }

                return counts;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_FoldDeclaration_When_NotFirstInThenBlock()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if ({|#0:value is Group|})
                {
                    Use(1);
                    var current = (Group)value;

                    return current.Count;
                }

                return 0;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (value is Group current)
                {
                    Use(1);

                    return current.Count;
                }

                return 0;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_FoldDeclaration_When_OtherCastInCondition()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if ({|#0:value is Group|} && ((Group)value).Count > 0)
                {
                    Use(1);
                    var current = (Group)value;

                    return current.Count;
                }

                return 0;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (value is Group current && current.Count > 0)
                {
                    Use(1);

                    return current.Count;
                }

                return 0;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_FoldDeclaration_When_TypedAsCheckedType()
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

                Group current = (Group)value;

                return current.Count;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (value is not Group current)
                {
                    return 0;
                }

                return current.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_FoldFirst_When_TwoDeclarations()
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

                var current = (Group)value;
                var other = (Group)value;

                return current.Count + other.Count;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (value is not Group current)
                {
                    return 0;
                }

                var other = current;

                return current.Count + other.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_KeepBlankLine_When_FoldedDeclarationFollowsBlankLine()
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

                var current = (Group)value;
                Use(current.Size);

                return current.Count;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (value is not Group current)
                {
                    return 0;
                }

                Use(current.Size);

                return current.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_KeepComment_When_CommentAboveStatementAfterDeclaration()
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

                var current = (Group)value;
                // the group's size
                Use(current.Size);

                return current.Count;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (value is not Group current)
                {
                    return 0;
                }

                // the group's size
                Use(current.Size);

                return current.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_KeepIndentation_When_NextStatementSharesDeclarationLine()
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
                var current = (Group)value; Use(current);

                return current.Count;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (value is not Group current)
                {
                    return 0;
                }
                Use(current);

                return current.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_CommentAboveDeclaration()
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

                // the current group
                var current = (Group)value;

                return current.Count;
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

                // the current group
                var current = group;

                return current.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_DeclarationInNestedBlock()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value, bool flag)
            {
                if ({|#0:value is not Group|})
                {
                    return 0;
                }

                if (flag)
                {
                    var current = (Group)value;

                    return current.Count;
                }

                return 0;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value, bool flag)
            {
                if (value is not Group group)
                {
                    return 0;
                }

                if (flag)
                {
                    var current = group;

                    return current.Count;
                }

                return 0;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_DeclaredAsObject()
    {
        // arrange
        var source = WithChecks(
            """
            object M(object value)
            {
                if ({|#0:value is not Group|})
                {
                    return 0;
                }

                object current = (Group)value;

                return current;
            }
            """);
        var fixedSource = WithChecks(
            """
            object M(object value)
            {
                if (value is not Group group)
                {
                    return 0;
                }

                object current = group;

                return current;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_DeclaredNullable()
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

                Group? group = (Group)value;

                return group.Count;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (value is not Group group1)
                {
                    return 0;
                }

                Group? group = group1;

                return group.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_DeclaredWithAwaitUsing()
    {
        // arrange
        var source = WithChecks(
            """
            public sealed class AsyncHandle : IAsyncDisposable
            {
                public int Id => 1;

                public ValueTask DisposeAsync() => default;
            }

            async Task<int> M(object value)
            {
                if ({|#0:value is not AsyncHandle|})
                {
                    return 0;
                }

                await using var current = (AsyncHandle)value;

                return current.Id;
            }
            """);
        var fixedSource = WithChecks(
            """
            public sealed class AsyncHandle : IAsyncDisposable
            {
                public int Id => 1;

                public ValueTask DisposeAsync() => default;
            }

            async Task<int> M(object value)
            {
                if (value is not AsyncHandle asyncHandle)
                {
                    return 0;
                }

                await using var current = asyncHandle;

                return current.Id;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "AsyncHandle").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_DeclaredWithUsing()
    {
        // arrange
        var source = WithChecks(
            """
            public sealed class Handle : IDisposable
            {
                public int Id => 1;

                public void Dispose() { }
            }

            int M(object value)
            {
                if ({|#0:value is not Handle|})
                {
                    return 0;
                }

                using var current = (Handle)value;

                return current.Id;
            }
            """);
        var fixedSource = WithChecks(
            """
            public sealed class Handle : IDisposable
            {
                public int Id => 1;

                public void Dispose() { }
            }

            int M(object value)
            {
                if (value is not Handle handle)
                {
                    return 0;
                }

                using var current = handle;

                return current.Id;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Handle").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_DirectiveAboveDeclaration()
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

                #region Cast
                var current = (Group)value;
                #endregion

                return current.Count;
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

                #region Cast
                var current = group;
                #endregion

                return current.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_ElseDeclaresSameName()
    {
        // arrange
        var source = WithChecks(
            """
            void M(object value)
            {
                if ({|#0:value is Group|})
                {
                    Use(1);
                    var current = (Group)value;
                    Use(current.Count);
                }
                else
                {
                    var current = new Group();
                    Use(current.Count);
                }
            }
            """);
        var fixedSource = WithChecks(
            """
            void M(object value)
            {
                if (value is Group group)
                {
                    Use(1);
                    var current = group;
                    Use(current.Count);
                }
                else
                {
                    var current = new Group();
                    Use(current.Count);
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_GotoCaseRunsIfAgainAndLambdaCapturesLocal()
    {
        // arrange
        var source = WithChecks(
            """
            List<Func<int>> M(object value, int mode)
            {
                var counts = new List<Func<int>>();

                switch (mode)
                {
                    case 1:
                        if ({|#0:value is Group|})
                        {
                            Use(1);
                            var current = (Group)value;
                            counts.Add(() => current.Count);
                        }

                        if (counts.Count < 3)
                        {
                            goto case 1;
                        }

                        break;
                }

                return counts;
            }
            """);
        var fixedSource = WithChecks(
            """
            List<Func<int>> M(object value, int mode)
            {
                var counts = new List<Func<int>>();

                switch (mode)
                {
                    case 1:
                        if (value is Group group)
                        {
                            Use(1);
                            var current = group;
                            counts.Add(() => current.Count);
                        }

                        if (counts.Count < 3)
                        {
                            goto case 1;
                        }

                        break;
                }

                return counts;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_GotoDefaultRunsIfAgainAndLambdaCapturesLocal()
    {
        // arrange
        var source = WithChecks(
            """
            List<Func<int>> M(object value, int mode)
            {
                var counts = new List<Func<int>>();

                switch (mode)
                {
                    default:
                        if ({|#0:value is Group|})
                        {
                            Use(1);
                            var current = (Group)value;
                            counts.Add(() => current.Count);
                        }

                        if (counts.Count < 3)
                        {
                            goto default;
                        }

                        break;
                }

                return counts;
            }
            """);
        var fixedSource = WithChecks(
            """
            List<Func<int>> M(object value, int mode)
            {
                var counts = new List<Func<int>>();

                switch (mode)
                {
                    default:
                        if (value is Group group)
                        {
                            Use(1);
                            var current = group;
                            counts.Add(() => current.Count);
                        }

                        if (counts.Count < 3)
                        {
                            goto default;
                        }

                        break;
                }

                return counts;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_GotoRunsIfAgainAndLambdaCapturesLocal()
    {
        // arrange
        var source = WithChecks(
            """
            List<Func<int>> M(object value)
            {
                var counts = new List<Func<int>>();

            again:
                if ({|#0:value is Group|})
                {
                    Use(1);
                    var current = (Group)value;
                    counts.Add(() => current.Count);
                }

                if (counts.Count < 3)
                {
                    goto again;
                }

                return counts;
            }
            """);
        var fixedSource = WithChecks(
            """
            List<Func<int>> M(object value)
            {
                var counts = new List<Func<int>>();

            again:
                if (value is Group group)
                {
                    Use(1);
                    var current = group;
                    counts.Add(() => current.Count);
                }

                if (counts.Count < 3)
                {
                    goto again;
                }

                return counts;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_GotoRunsIfAgainAndLambdaCapturesLocalInElse()
    {
        // arrange
        var source = WithChecks(
            """
            List<Func<int>> M(object value)
            {
                var counts = new List<Func<int>>();

            again:
                if ({|#0:value is not Group|})
                {
                    Use(1);
                }
                else
                {
                    var current = (Group)value;
                    counts.Add(() => current.Count);
                }

                if (counts.Count < 3)
                {
                    goto again;
                }

                return counts;
            }
            """);
        var fixedSource = WithChecks(
            """
            List<Func<int>> M(object value)
            {
                var counts = new List<Func<int>>();

            again:
                if (value is not Group group)
                {
                    Use(1);
                }
                else
                {
                    var current = group;
                    counts.Add(() => current.Count);
                }

                if (counts.Count < 3)
                {
                    goto again;
                }

                return counts;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_GotoSwitchLabelRunsIfAgainAndLambdaCapturesLocal()
    {
        // arrange
        var source = WithChecks(
            """
            List<Func<int>> M(object value, int mode)
            {
                var counts = new List<Func<int>>();

                switch (mode)
                {
                    case 1:
                    again:
                        if ({|#0:value is Group|})
                        {
                            Use(1);
                            var current = (Group)value;
                            counts.Add(() => current.Count);
                        }

                        if (counts.Count < 3)
                        {
                            goto again;
                        }

                        break;
                }

                return counts;
            }
            """);
        var fixedSource = WithChecks(
            """
            List<Func<int>> M(object value, int mode)
            {
                var counts = new List<Func<int>>();

                switch (mode)
                {
                    case 1:
                    again:
                        if (value is Group group)
                        {
                            Use(1);
                            var current = group;
                            counts.Add(() => current.Count);
                        }

                        if (counts.Count < 3)
                        {
                            goto again;
                        }

                        break;
                }

                return counts;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_LambdaLocalShadowsLocal()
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

                var current = (Group)value;
                Func<int> count = () =>
                {
                    var current = 5;

                    return ((Group)value).Count + current;
                };

                return current.Count + count();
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

                var current = group;
                Func<int> count = () =>
                {
                    var current = 5;

                    return group.Count + current;
                };

                return current.Count + count();
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_LambdaParameterShadowsLocal()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value, Group other)
            {
                if ({|#0:value is not Group|})
                {
                    return 0;
                }

                var current = (Group)value;
                Func<Group, int> count = current => ((Group)value).Count;

                return current.Count + count(other);
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value, Group other)
            {
                if (value is not Group group)
                {
                    return 0;
                }

                var current = group;
                Func<Group, int> count = current => group.Count;

                return current.Count + count(other);
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_LocalBoundByRef()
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

                var group = (Group)value;
                ref var alias = ref group;
                Use(alias);

                return group.Count;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (value is not Group group1)
                {
                    return 0;
                }

                var group = group1;
                ref var alias = ref group;
                Use(alias);

                return group.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_LocalPassedByRef()
    {
        // arrange
        var source = WithChecks(
            """
            private static void Refresh(ref Group group) { }

            int M(object value)
            {
                if ({|#0:value is not Group|})
                {
                    return 0;
                }

                var group = (Group)value;
                Refresh(ref group);

                return group.Count;
            }
            """);
        var fixedSource = WithChecks(
            """
            private static void Refresh(ref Group group) { }

            int M(object value)
            {
                if (value is not Group group1)
                {
                    return 0;
                }

                var group = group1;
                Refresh(ref group);

                return group.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_LocalWrittenLater()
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

                var group = (Group)value;
                Use(group);
                group = new Group();

                return group.Count;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                if (value is not Group group1)
                {
                    return 0;
                }

                var group = group1;
                Use(group);
                group = new Group();

                return group.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_Replace_When_TopLevelGotoRunsIfAgainAndLambdaCapturesLocal()
    {
        // arrange
        const string source =
            """
            using System;
            using System.Collections.Generic;

            object value = args.Length > 0 ? args[0] : 1;
            var lengths = new List<Func<int>>();

            again:
            if ({|#0:value is string|})
            {
                Console.WriteLine();
                var text = (string)value;
                lengths.Add(() => text.Length);
            }

            if (lengths.Count < 3)
            {
                goto again;
            }
            """;
        const string fixedSource =
            """
            using System;
            using System.Collections.Generic;

            object value = args.Length > 0 ? args[0] : 1;
            var lengths = new List<Func<int>>();

            again:
            if (value is string v)
            {
                Console.WriteLine();
                var text = v;
                lengths.Add(() => text.Length);
            }

            if (lengths.Count < 3)
            {
                goto again;
            }
            """;
        var test = CreateTest(source, fixedSource, Diagnostic("value", "string").WithLocation(0));
        test.TestState.OutputKind = OutputKind.ConsoleApplication;

        // act & assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Fix_Should_Replace_When_VarNamesType()
    {
        // arrange
        var source = WithChecks(
            """
            public sealed class var
            {
                public int Count => 0;

                public static implicit operator var(Group group) => new();
            }

            int M(object value)
            {
                if ({|#0:value is not Group|})
                {
                    return 0;
                }

                var current = (Group)value;

                return current.Count;
            }
            """);
        var fixedSource = WithChecks(
            """
            public sealed class var
            {
                public int Count => 0;

                public static implicit operator var(Group group) => new();
            }

            int M(object value)
            {
                if (value is not Group group)
                {
                    return 0;
                }

                var current = group;

                return current.Count;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Group").WithLocation(0));
    }
}
