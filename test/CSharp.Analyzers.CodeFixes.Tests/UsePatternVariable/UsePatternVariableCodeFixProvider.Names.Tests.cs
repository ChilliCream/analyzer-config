namespace ChilliCream.CSharp.Analyzers.CodeFixes.Tests;

public sealed partial class UsePatternVariableCodeFixProviderTests
{
    [Fact]
    public async Task Fix_Should_AppendNumber_When_FieldHasName()
    {
        // arrange
        var source = WithChecks(
            """
            private readonly int v = 1;

            int M(object value) => {|#0:value is string|} ? ((string)value).Length + v : 0;
            """);
        var fixedSource = WithChecks(
            """
            private readonly int v = 1;

            int M(object value) => value is string v1 ? v1.Length + v : 0;
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "string").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_AppendNumber_When_LambdaParameterHasName()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                Func<int, int> twice = v => v * 2;

                return {|#0:value is string|} ? twice(((string)value).Length) : 0;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                Func<int, int> twice = v => v * 2;

                return value is string v1 ? twice(v1.Length) : 0;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "string").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_AppendNumber_When_LaterLocalInEnclosingBlock()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                {
                    if ({|#0:value is string|})
                    {
                        Use((string)value);
                    }
                }

                var v = 2;

                return v;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                {
                    if (value is string v1)
                    {
                        Use(v1);
                    }
                }

                var v = 2;

                return v;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "string").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_AppendNumber_When_LocalHasName()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                var v = 1;

                return {|#0:value is string|} ? ((string)value).Length + v : 0;
            }
            """);
        var fixedSource = WithChecks(
            """
            int M(object value)
            {
                var v = 1;

                return value is string v1 ? v1.Length + v : 0;
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "string").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_AppendNumber_When_NameIsContextualKeyword()
    {
        // arrange
        var source = WithChecks(
            """
            TField? M<TField>(object value) where TField : class =>
                {|#0:value is TField|} ? (TField)value : null;
            """);
        var fixedSource = WithChecks(
            """
            TField? M<TField>(object value) where TField : class =>
                value is TField field1 ? field1 : null;
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "TField").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_AppendNumber_When_NameIsKeyword()
    {
        // arrange
        var source = WithChecks(
            "int M(object value) => {|#0:value is Event|} ? ((Event)value).Id : 0;");
        var fixedSource = WithChecks(
            "int M(object value) => value is Event event1 ? event1.Id : 0;");

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Event").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_AppendNumber_When_NameIsWhereKeyword()
    {
        // arrange
        var source = WithChecks(
            "int M(object value) => {|#0:value is Where|} ? ((Where)value).Id : 0;");
        var fixedSource = WithChecks(
            "int M(object value) => value is Where where1 ? where1.Id : 0;");

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Where").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_AppendNumber_When_OtherSwitchSectionHasName()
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

                        return ((string)value).Length;
                    default:
                        var v = 0;

                        return v;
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
                        if (value is not string v1)
                        {
                            return 0;
                        }

                        return v1.Length;
                    default:
                        var v = 0;

                        return v;
                }
            }
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "string").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_AppendNumber_When_ParameterHasName()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value, int v) =>
                {|#0:value is string|} ? ((string)value).Length + v : 0;
            """);
        var fixedSource = WithChecks(
            """
            int M(object value, int v) =>
                value is string v1 ? v1.Length + v : 0;
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "string").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_AppendNumber_When_UnusedFieldHasName()
    {
        // arrange
        var source = WithChecks(
            """
            public int v;

            int M(object value) => {|#0:value is string|} ? ((string)value).Length : 0;
            """);
        var fixedSource = WithChecks(
            """
            public int v;

            int M(object value) => value is string v1 ? v1.Length : 0;
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "string").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_CamelCaseName_When_TypeNameHasSeveralWords()
    {
        // arrange
        var source = WithChecks(
            "int M(object value) => {|#0:value is ObjectType|} ? ((ObjectType)value).Depth : 0;");
        var fixedSource = WithChecks(
            "int M(object value) => value is ObjectType objectType ? objectType.Depth : 0;");

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "ObjectType").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_DropPrefix_When_TypeIsInterface()
    {
        // arrange
        var source = WithChecks(
            "string M(object value) => {|#0:value is IError|} ? ((IError)value).Code : \"\";");
        var fixedSource = WithChecks(
            "string M(object value) => value is IError error ? error.Code : \"\";");

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "IError").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_DropPrefix_When_TypeIsTypeParameter()
    {
        // arrange
        var source = WithChecks(
            """
            TItem? M<TItem>(object value) where TItem : class =>
                {|#0:value is TItem|} ? (TItem)value : null;
            """);
        var fixedSource = WithChecks(
            """
            TItem? M<TItem>(object value) where TItem : class =>
                value is TItem item ? item : null;
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "TItem").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_KeepFirstLetter_When_InterfaceNameHasNoPrefix()
    {
        // arrange
        var source = WithChecks(
            "int M(object value) => {|#0:value is Inventory|} ? ((Inventory)value).Count : 0;");
        var fixedSource = WithChecks(
            "int M(object value) => value is Inventory inventory ? inventory.Count : 0;");

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Inventory").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_KeepFirstLetter_When_TypeParameterNameHasNoPrefix()
    {
        // arrange
        var source = WithChecks(
            """
            Tag? M<Tag>(object value) where Tag : class =>
                {|#0:value is Tag|} ? (Tag)value : null;
            """);
        var fixedSource = WithChecks(
            """
            Tag? M<Tag>(object value) where Tag : class =>
                value is Tag tag ? tag : null;
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "Tag").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_LowercaseLeadingAcronym_When_TypeNameStartsWithAcronym()
    {
        // arrange
        var source = WithChecks(
            """
            string M(object value) =>
                {|#0:value is HTTPRequest|} ? ((HTTPRequest)value).Path : "";
            """);
        var fixedSource = WithChecks(
            """
            string M(object value) =>
                value is HTTPRequest httpRequest ? httpRequest.Path : "";
            """);

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "HTTPRequest").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_LowercaseWord_When_TypeNameIsAcronym()
    {
        // arrange
        var source = WithChecks(
            "string M(object value) => {|#0:value is URL|} ? ((URL)value).Host : \"\";");
        var fixedSource = WithChecks(
            "string M(object value) => value is URL url ? url.Host : \"\";");

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "URL").WithLocation(0));
    }

    [Fact]
    public async Task Fix_Should_UseV_When_TypeIsArray()
    {
        // arrange
        var source = WithChecks(
            "int M(object value) => {|#0:value is int[]|} ? ((int[])value).Length : 0;");
        var fixedSource = WithChecks("int M(object value) => value is int[] v ? v.Length : 0;");

        // act & assert
        await VerifyAsync(source, fixedSource, Diagnostic("value", "int[]").WithLocation(0));
    }
}
