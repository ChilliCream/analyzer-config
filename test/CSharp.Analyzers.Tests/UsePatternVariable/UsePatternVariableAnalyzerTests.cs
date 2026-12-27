using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace ChilliCream.CSharp.Analyzers.Tests;

public sealed partial class UsePatternVariableAnalyzerTests
{
    [StringSyntax("C#-test")]
    private const string Checks =
        """
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Linq.Expressions;
        using System.Threading.Tasks;

        public class Item
        {
            public int Size => 1;

            public static Item operator +(Item left, Item right) => left;

            public static Item operator ++(Item item) => item;
        }

        public sealed class Group : Item
        {
            public int Count => 2;
        }

        public interface IShape
        {
            int Area { get; }
        }

        public class Circle : IShape
        {
            public int Area => 3;

            public int Radius => 1;
        }

        public class Label
        {
            public string Text => "";

            public static explicit operator Label(Item item) => new();
        }

        public enum Mode
        {
            On,
            Off
        }

        public readonly struct Point(int x)
        {
            public int X => x;
        }

        public struct Counter
        {
            public int Value;
        }

        public partial class Checks
        {
            public static void Use(object value) { }

            public static void Use(object first, object second) { }

            public static object Next() => new();

            public static bool Replace(object current, out object next)
            {
                next = current;

                return true;
            }

            public static void Swap(ref object value) { }

            public static bool TryGet(out object value)
            {
                value = new();

                return true;
            }
        }
        """;

    [Fact]
    public void SupportedDiagnostics_Should_HaveRuleMetadata_When_AnalyzerIsCreated()
    {
        // arrange
        var analyzer = new UsePatternVariableAnalyzer();

        // act
        var descriptor = Assert.Single(analyzer.SupportedDiagnostics);

        // assert
        Assert.Equal("CCA0005", descriptor.Id);
        Assert.Equal("Use a pattern variable instead of a cast", descriptor.Title.ToString());
        Assert.Equal(
            "Use a pattern variable instead of casting '{0}' to '{1}'",
            descriptor.MessageFormat.ToString());
        Assert.Equal("Style", descriptor.Category);
        Assert.Equal(DiagnosticSeverity.Info, descriptor.DefaultSeverity);
        Assert.True(descriptor.IsEnabledByDefault);
        Assert.Empty(descriptor.CustomTags);
        Assert.Equal(
            "https://github.com/ChilliCream/analyzer-config/blob/main/docs/rules/CCA0005.md",
            descriptor.HelpLinkUri);
    }

    private static CSharpAnalyzerTest<UsePatternVariableAnalyzer, DefaultVerifier> CreateTest(
        [StringSyntax("C#-test")] string source,
        ReferenceAssemblies? referenceAssemblies = null)
    {
        return new CSharpAnalyzerTest<UsePatternVariableAnalyzer, DefaultVerifier>
        {
            ReferenceAssemblies = referenceAssemblies ?? ReferenceAssemblies.Net.Net100,
            TestCode = source
        };
    }

    private static DiagnosticResult Diagnostic(string variable, string type)
    {
        return new DiagnosticResult("CCA0005", DiagnosticSeverity.Info)
            .WithArguments(variable, type);
    }

    private static Task VerifyAsync(
        [StringSyntax("C#-test")] string source,
        params DiagnosticResult[] expected)
    {
        var test = CreateTest(source);
        test.ExpectedDiagnostics.AddRange(expected);

        return test.RunAsync(TestContext.Current.CancellationToken);
    }

    private static string WithChecks([StringSyntax("C#-test")] string members)
    {
        return
            $$"""
            {{Checks}}

            public partial class Checks
            {
            {{members}}
            }
            """;
    }
}
