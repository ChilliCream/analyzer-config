using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ChilliCream.CSharp.Analyzers;

internal sealed class TypeCheck(
    ExpressionSyntax syntax,
    ISymbol variable,
    ITypeSymbol type,
    bool isNegated,
    SyntaxNode scopeNode,
    SyntaxNode function)
{
    public SyntaxNode Function { get; } = function;

    public bool IsNegated { get; } = isNegated;

    public SyntaxNode ScopeNode { get; } = scopeNode;

    public ExpressionSyntax Syntax { get; } = syntax;

    public ITypeSymbol Type { get; } = type;

    public ISymbol Variable { get; } = variable;
}
