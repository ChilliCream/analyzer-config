using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace ChilliCream.Analyzers;

internal static class PatternVariableFix
{
    public static async Task<Document> ApplyAsync(
        Document document,
        SyntaxAnnotation checkAnnotation,
        SyntaxAnnotation castAnnotation,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var semanticModel = await document
            .GetSemanticModelAsync(cancellationToken)
            .ConfigureAwait(false);

        if (root?.GetAnnotatedNodes(checkAnnotation).SingleOrDefault()
                is not ExpressionSyntax check
            || semanticModel?.GetOperation(check, cancellationToken) is not { } operation
            || GetCheckedType(operation) is not { } type)
        {
            return document;
        }

        var name = PatternVariableNames.GetUniqueName(semanticModel, check, type);
        var casts = root.GetAnnotatedNodes(castAnnotation);
        var fixedRoot = root.ReplaceNodes(
            casts.Append(check),
            (original, rewritten) => original == check
                ? DeclarePatternVariable(rewritten, name)
                : ReplaceCast(original, name));

        return document.WithSyntaxRoot(fixedRoot);
    }

    private static DeclarationPatternSyntax CreateDeclarationPattern(TypeSyntax type, string name)
    {
        return SyntaxFactory
            .DeclarationPattern(
                type.WithTrailingTrivia(Space),
                SingleVariableDesignation(Identifier(name)))
            .WithTrailingTrivia(type.GetTrailingTrivia());
    }

    private static SyntaxNode DeclarePatternVariable(SyntaxNode check, string name)
    {
        switch (check)
        {
            case BinaryExpressionSyntax binary:
                return IsPatternExpression(
                        binary.Left,
                        binary.OperatorToken,
                        CreateDeclarationPattern((TypeSyntax)binary.Right, name));
            case IsPatternExpressionSyntax
            {
                Pattern: UnaryPatternSyntax { Pattern: var negated }
            } isPattern:
                var type = negated switch
                {
                    TypePatternSyntax typePattern => typePattern.Type,
                    ConstantPatternSyntax { Expression: TypeSyntax typeName } => typeName,
                    _ => ParseTypeName(negated.ToString()).WithTriviaFrom(negated)
                };

                return isPattern.ReplaceNode(negated, CreateDeclarationPattern(type, name));
            default:
                return check;
        }
    }

    private static ITypeSymbol? GetCheckedType(IOperation operation)
    {
        return operation switch
        {
            IIsTypeOperation isType => isType.TypeOperand,
            IIsPatternOperation
            {
                Pattern: INegatedPatternOperation { Pattern: ITypePatternOperation typePattern }
            } => typePattern.MatchedType,
            _ => null
        };
    }

    private static bool IsIdentifierCharacter(char character)
    {
        return char.IsLetterOrDigit(character) || character == '_';
    }

    private static IdentifierNameSyntax ReplaceCast(SyntaxNode cast, string name)
    {
        var leadingTrivia = cast.GetLeadingTrivia();
        var trailingTrivia = cast.GetTrailingTrivia();
        var previousToken = cast.GetFirstToken().GetPreviousToken();
        var nextToken = cast.GetLastToken().GetNextToken();

        if (!leadingTrivia.Any()
            && !previousToken.TrailingTrivia.Any()
            && previousToken.Text.Length > 0
            && IsIdentifierCharacter(previousToken.Text[previousToken.Text.Length - 1]))
        {
            leadingTrivia = TriviaList(Space);
        }

        if (!trailingTrivia.Any()
            && !nextToken.LeadingTrivia.Any()
            && nextToken.Text.Length > 0
            && IsIdentifierCharacter(nextToken.Text[0]))
        {
            trailingTrivia = TriviaList(Space);
        }

        return IdentifierName(name)
            .WithLeadingTrivia(leadingTrivia)
            .WithTrailingTrivia(trailingTrivia);
    }
}
