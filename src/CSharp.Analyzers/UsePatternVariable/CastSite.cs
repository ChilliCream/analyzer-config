using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ChilliCream.CSharp.Analyzers;

internal readonly struct CastSite(
    CastExpressionSyntax cast,
    ExpressionSyntax replaced,
    SyntaxNode anchor)
{
    public SyntaxNode Anchor { get; } = anchor;

    public CastExpressionSyntax Cast { get; } = cast;

    public ExpressionSyntax Replaced { get; } = replaced;
}
