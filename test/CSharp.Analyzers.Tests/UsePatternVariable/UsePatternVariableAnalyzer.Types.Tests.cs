using Microsoft.CodeAnalysis.Testing;

namespace ChilliCream.CSharp.Analyzers.Tests;

public sealed partial class UsePatternVariableAnalyzerTests
{
    [Fact]
    public async Task Analyze_Should_Report_When_TypeIsDateTimeOnNetStandard()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) => {|#0:value is DateTime|} ? {|#1:((DateTime)value)|}.Year : 0;
            """);

        var test = CreateTest(source, ReferenceAssemblies.NetStandard.NetStandard20);
        test.ExpectedDiagnostics.Add(
            Diagnostic("value", "DateTime").WithLocation(0).WithLocation(1));

        // act & assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Analyze_Should_Report_When_TypeIsEnum()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) => {|#0:value is Mode|} ? (int){|#1:(Mode)value|} : 0;
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "Mode").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_TypeIsInt()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) => {|#0:value is int|} ? {|#1:(int)value|} : 0;
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "int").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_TypeIsInterface()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) => {|#0:value is IShape|} ? {|#1:((IShape)value)|}.Area : 0;
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "IShape").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_TypeIsIntOnNetStandard()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) => {|#0:value is int|} ? {|#1:(int)value|} : 0;
            """);

        var test = CreateTest(source, ReferenceAssemblies.NetStandard.NetStandard20);
        test.ExpectedDiagnostics.Add(Diagnostic("value", "int").WithLocation(0).WithLocation(1));

        // act & assert
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Analyze_Should_Report_When_TypeIsReadOnlyStruct()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) => {|#0:value is Point|} ? {|#1:((Point)value)|}.X : 0;
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "Point").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_TypeIsTypeParameterConstrainedToClass()
    {
        // arrange
        var source = WithChecks(
            """
            TItem? M<TItem>(object value)
                where TItem : class
                => {|#0:value is TItem|} ? {|#1:(TItem)value|} : null;
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "TItem").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_VariableHasInterfaceType()
    {
        // arrange
        var source = WithChecks(
            """
            int M(IShape shape) => {|#0:shape is Circle|} ? {|#1:((Circle)shape)|}.Radius : 0;
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("shape", "Circle").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_Report_When_VariableTypeConstrainedToClass()
    {
        // arrange
        var source = WithChecks(
            """
            int M<TValue>(TValue value)
                where TValue : class
                => {|#0:value is IShape|} ? {|#1:((IShape)value)|}.Area : 0;
            """);

        // act & assert
        await VerifyAsync(source, Diagnostic("value", "IShape").WithLocation(0).WithLocation(1));
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastAddsNullableAnnotation()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) => value is string ? ((string?)value)!.Length : 0;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_CastChangesTypeArgumentAnnotation()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) => value is List<string> ? ((List<string?>)value).Count : 0;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_TypeIsDynamic()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value)
            {
                if (value is dynamic)
                {
                    return ((dynamic)value).Length;
                }

                return 0;
            }
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_TypeIsMutableStruct()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) => value is Counter ? ((Counter)value).Value : 0;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_TypeIsNullable()
    {
        // arrange
        var source = WithChecks(
            """
            int M(object value) => value is Nullable<int> ? ((Nullable<int>)value).Value : 0;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_TypeIsUnconstrainedTypeParameter()
    {
        // arrange
        var source = WithChecks(
            """
            TValue? M<TValue>(object value) => value is TValue ? (TValue)value : default;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_UserDefinedConversion()
    {
        // arrange
        var source = WithChecks(
            """
            string M(Item item) => item is Label ? ((Label)item).Text : "";
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_VariableIsDynamic()
    {
        // arrange
        var source = WithChecks(
            """
            int M(dynamic value) => value is string ? ((string)value).Length : 0;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_VariableIsUnconstrainedTypeParameter()
    {
        // arrange
        var source = WithChecks(
            """
            int M<TValue>(TValue value) => value is IShape ? ((IShape)value).Area : 0;
            """);

        // act & assert
        await VerifyAsync(source);
    }

    [Fact]
    public async Task Analyze_Should_ReportNothing_When_VariableIsValueType()
    {
        // arrange
        var source = WithChecks(
            """
            int M(int number)
                => number is IComparable ? ((IComparable)number).CompareTo(0) : 0;
            """);

        // act & assert
        await VerifyAsync(source);
    }
}
