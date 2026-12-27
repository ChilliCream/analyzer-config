using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ChilliCream.CSharp.Analyzers.CodeFixes;

internal static class PatternVariableNames
{
    private const string FallbackName = "v";

    private static readonly Regex s_words = new(
        "[A-Z]+(?![a-z])|[A-Z]?[a-z]+|[0-9]+",
        RegexOptions.CultureInvariant);

    public static string GetBaseName(ITypeSymbol type)
    {
        if (type.SpecialType is SpecialType.System_Object
                or SpecialType.System_String
                or SpecialType.System_Boolean
                or SpecialType.System_Char
                or SpecialType.System_SByte
                or SpecialType.System_Byte
                or SpecialType.System_Int16
                or SpecialType.System_UInt16
                or SpecialType.System_Int32
                or SpecialType.System_UInt32
                or SpecialType.System_Int64
                or SpecialType.System_UInt64
                or SpecialType.System_Single
                or SpecialType.System_Double
                or SpecialType.System_Decimal
            || type.IsNativeIntegerType
            || type is IArrayTypeSymbol or IPointerTypeSymbol
            || type.IsTupleType
            || type.Name.Length == 0)
        {
            return FallbackName;
        }

        var name = type.Name;

        if (((type.TypeKind == TypeKind.Interface && name[0] == 'I')
                || (type.TypeKind == TypeKind.TypeParameter && name[0] == 'T'))
            && name.Length > 1
            && char.IsUpper(name[1]))
        {
            name = name.Substring(1);
        }

        var word = s_words.Match(name);

        if (!word.Success)
        {
            return FallbackName;
        }

        var lowercased = word.Value.All(char.IsUpper)
            ? word.Value.ToLowerInvariant()
            : char.ToLowerInvariant(word.Value[0]) + word.Value.Substring(1);

        return name.Substring(0, word.Index)
            + lowercased
            + name.Substring(word.Index + word.Length);
    }

    public static SyntaxNode GetEnclosingMember(SyntaxNode node)
    {
        return node
            .Ancestors()
            .First(ancestor => ancestor is MemberDeclarationSyntax and not GlobalStatementSyntax
                or CompilationUnitSyntax);
    }

    public static string GetUniqueName(
        SemanticModel semanticModel,
        ExpressionSyntax check,
        ITypeSymbol type,
        IReadOnlyCollection<string> reservedNames)
    {
        var baseName = GetBaseName(type);
        var identifiers = new HashSet<string>(
            GetEnclosingMember(check)
                .DescendantTokens()
                .Where(token => token.IsKind(SyntaxKind.IdentifierToken))
                .Select(token => token.ValueText));
        var name = baseName;

        for (var suffix = 1; IsTaken(name); suffix++)
        {
            name = baseName + suffix.ToString(CultureInfo.InvariantCulture);
        }

        return name;

        bool IsTaken(string candidate)
        {
            var contextualKind = SyntaxFacts.GetContextualKeywordKind(candidate);

            // A contextual keyword that is a keyword only in a query expression or an attribute
            // target is free.
            return SyntaxFacts.GetKeywordKind(candidate) != SyntaxKind.None
                || (contextualKind is not (SyntaxKind.None
                        or SyntaxKind.AssemblyKeyword
                        or SyntaxKind.MethodKeyword
                        or SyntaxKind.ModuleKeyword
                        or SyntaxKind.ParamKeyword
                        or SyntaxKind.PropertyKeyword
                        or SyntaxKind.TypeKeyword
                        or SyntaxKind.TypeVarKeyword)
                    && (contextualKind is SyntaxKind.WhereKeyword
                        || !SyntaxFacts.IsQueryContextualKeyword(contextualKind)))
                || !semanticModel.LookupSymbols(check.SpanStart, name: candidate).IsEmpty
                || identifiers.Contains(candidate)
                || reservedNames.Contains(candidate);
        }
    }
}
