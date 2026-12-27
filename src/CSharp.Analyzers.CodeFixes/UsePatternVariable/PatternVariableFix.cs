using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace ChilliCream.CSharp.Analyzers.CodeFixes;

internal static class PatternVariableFix
{
    public static async Task<Document> ApplyAsync(
        Document document,
        SyntaxAnnotation checkAnnotation,
        SyntaxAnnotation castAnnotation,
        IReadOnlyCollection<string> reservedNames,
        CancellationToken cancellationToken)
    {
        var semanticModel = await document
            .GetSemanticModelAsync(cancellationToken)
            .ConfigureAwait(false);

        if (semanticModel is null
            || FindCheckAndCasts(semanticModel, checkAnnotation, castAnnotation, cancellationToken)
                is not (var check, var type, var casts))
        {
            return document;
        }

        var declaration = FindFoldableDeclaration(
            semanticModel,
            check,
            type,
            casts,
            cancellationToken);
        var name = declaration?.Declaration.Variables[0].Identifier.Text
            ?? PatternVariableNames.GetUniqueName(semanticModel, check, type, reservedNames);
        var nextStatement = declaration
            ?.Parent
            ?.ChildNodes()
            .SkipWhile(node => node != declaration)
            .Skip(1)
            .FirstOrDefault();
        var removal = new SyntaxAnnotation();
        SyntaxNode?[] statements = [declaration, nextStatement];
        var fixedRoot = semanticModel.SyntaxTree
            .GetRoot(cancellationToken)
            .ReplaceNodes(
                casts
                    .Where(cast => declaration?.Contains(cast) != true)
                    .Append<SyntaxNode>(check)
                    .Concat(statements.OfType<SyntaxNode>()),
                Rewrite);

        if (fixedRoot.GetAnnotatedNodes(removal).SingleOrDefault() is { } removedDeclaration)
        {
            fixedRoot = fixedRoot.RemoveNode(removedDeclaration, SyntaxRemoveOptions.KeepNoTrivia)!;
        }

        return document.WithSyntaxRoot(fixedRoot);

        SyntaxNode Rewrite(SyntaxNode original, SyntaxNode rewritten)
        {
            if (original == check)
            {
                return DeclarePatternVariable(rewritten, name);
            }

            if (original == declaration)
            {
                return rewritten.WithAdditionalAnnotations(removal);
            }

            if (original == nextStatement)
            {
                var takenOverTrivia = GetTakenOverTrivia(declaration!, original);

                return rewritten.WithLeadingTrivia(
                    takenOverTrivia.AddRange(rewritten.GetLeadingTrivia()));
            }

            return ReplaceCast(original, name);
        }
    }

    public static (string BaseName, SyntaxNode Member)? GetGeneratedBaseName(
        SemanticModel semanticModel,
        SyntaxAnnotation checkAnnotation,
        SyntaxAnnotation castAnnotation,
        CancellationToken cancellationToken)
    {
        return FindCheckAndCasts(semanticModel, checkAnnotation, castAnnotation, cancellationToken)
                is (var check, var type, var casts)
            && FindFoldableDeclaration(semanticModel, check, type, casts, cancellationToken) is null
            ? (
                PatternVariableNames.GetBaseName(type),
                PatternVariableNames.GetEnclosingMember(check))
            : null;
    }

    private static DeclarationPatternSyntax CreateDeclarationPattern(TypeSyntax type, string name)
    {
        return DeclarationPattern(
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

    private static (ExpressionSyntax Check, ITypeSymbol Type, List<ExpressionSyntax> Casts)?
        FindCheckAndCasts(
            SemanticModel semanticModel,
            SyntaxAnnotation checkAnnotation,
            SyntaxAnnotation castAnnotation,
            CancellationToken cancellationToken)
    {
        var root = semanticModel.SyntaxTree.GetRoot(cancellationToken);

        if (root.GetAnnotatedNodes(checkAnnotation).SingleOrDefault() is not ExpressionSyntax check
            || semanticModel.GetOperation(check, cancellationToken) is not { } operation
            || GetCheckedType(operation) is not { } type)
        {
            return null;
        }

        List<ExpressionSyntax> casts =
            [.. root.GetAnnotatedNodes(castAnnotation).OfType<ExpressionSyntax>()];

        return (check, type, casts);
    }

    private static LocalDeclarationStatementSyntax? FindFoldableDeclaration(
        SemanticModel semanticModel,
        ExpressionSyntax check,
        ITypeSymbol type,
        List<ExpressionSyntax> casts,
        CancellationToken cancellationToken)
    {
        if (check.FirstAncestorOrSelf<StatementSyntax>() is not IfStatementSyntax ifStatement
            || !ifStatement.Condition.Span.Contains(check.Span))
        {
            return null;
        }

        foreach (var cast in casts)
        {
            if (cast.Parent is EqualsValueClauseSyntax
                {
                    Parent: VariableDeclaratorSyntax
                    {
                        Parent: VariableDeclarationSyntax
                        {
                            Variables.Count: 1,
                            Parent: LocalDeclarationStatementSyntax statement
                        }
                    }
                }
                && IsFoldable(
                    semanticModel,
                    ifStatement,
                    type,
                    statement,
                    casts.Where(other => other != cast),
                    cancellationToken))
            {
                return statement;
            }
        }

        return null;
    }

    private static SyntaxTriviaList GetBlankLines(SyntaxNode statement)
    {
        var lines = statement
            .GetLeadingTrivia()
            .TakeWhile(trivia => trivia.IsKind(SyntaxKind.WhitespaceTrivia)
                || trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            .ToList();
        var lastLineEnd = lines.FindLastIndex(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia));

        return TriviaList(lines.Take(lastLineEnd + 1));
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

    private static SyntaxTriviaList GetTakenOverTrivia(
        SyntaxNode declaration,
        SyntaxNode nextStatement)
    {
        if (!declaration.GetTrailingTrivia().Any(SyntaxKind.EndOfLineTrivia))
        {
            return declaration.GetLeadingTrivia();
        }

        return GetBlankLines(nextStatement).Any() ? default : GetBlankLines(declaration);
    }

    private static bool HasCheckedType(
        VariableDeclarationSyntax declaration,
        ILocalSymbol local,
        ITypeSymbol type)
    {
        return declaration.Type is not NullableTypeSyntax
            && SymbolEqualityComparer.IncludeNullability.Equals(
                local.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated),
                type.WithNullableAnnotation(NullableAnnotation.NotAnnotated));
    }

    private static bool HasPlainForm(LocalDeclarationStatementSyntax statement)
    {
        return statement.Declaration.Type is not (RefTypeSyntax or ScopedTypeSyntax)
            && !statement.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword)
            && !statement.UsingKeyword.IsKind(SyntaxKind.UsingKeyword)
            && !statement.Modifiers.Any()
            && !statement.HasComment(statement.FullSpan)
            && !statement.HasDirective(statement.FullSpan);
    }

    private static bool IsCapturedIn(
        ILocalSymbol local,
        BlockSyntax branch,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        var declaration = local.DeclaringSyntaxReferences.FirstOrDefault();

        return branch
            .DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Any(identifier => identifier.Identifier.ValueText == local.Name
                && semanticModel.GetOperation(identifier, cancellationToken) is { } reference
                && VariableAccess.IsReferenceTo(reference, local)
                && VariableAccess.IsInCapturingFunction(reference, declaration));
    }

    private static bool IsFoldable(
        SemanticModel semanticModel,
        IfStatementSyntax ifStatement,
        ITypeSymbol type,
        LocalDeclarationStatementSyntax statement,
        IEnumerable<ExpressionSyntax> otherCasts,
        CancellationToken cancellationToken)
    {
        var branch = statement.Parent is BlockSyntax block
            && (block == ifStatement.Statement || block == ifStatement.Else?.Statement)
                ? block
                : null;
        var member = PatternVariableNames.GetEnclosingMember(statement);

        return HasPlainForm(statement)
            && (branch is not null || IsInStatementListOf(statement, ifStatement))
            && semanticModel.GetDeclaredSymbol(
                    statement.Declaration.Variables[0],
                    cancellationToken)
                is ILocalSymbol local
            && HasCheckedType(statement.Declaration, local, type)
            && IsNeverWrittenOrAliased(semanticModel, member, local, cancellationToken)
            && (branch is null || IsNameFreeOutside(member, branch, local.Name))
            && (branch is null
                || !VariableAccess.CanRunAgainByJump(ifStatement)
                || !IsCapturedIn(local, branch, semanticModel, cancellationToken))
            && IsNotShadowedAtEveryCast(semanticModel, local, otherCasts);
    }

    private static bool IsIdentifierCharacter(char character)
    {
        return char.IsLetterOrDigit(character) || character == '_';
    }

    private static bool IsInStatementListOf(
        LocalDeclarationStatementSyntax statement,
        IfStatementSyntax ifStatement)
    {
        return statement.Parent == ifStatement.Parent
            && statement.Parent is BlockSyntax or SwitchSectionSyntax;
    }

    private static bool IsNameFreeOutside(SyntaxNode member, BlockSyntax branch, string name)
    {
        return !member
            .DescendantTokens()
            .Any(token => token.IsKind(SyntaxKind.IdentifierToken)
                && token.ValueText == name
                && !branch.Span.Contains(token.Span));
    }

    private static bool IsNeverWrittenOrAliased(
        SemanticModel semanticModel,
        SyntaxNode member,
        ILocalSymbol local,
        CancellationToken cancellationToken)
    {
        return !member
            .DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Any(identifier => identifier.Identifier.ValueText == local.Name
                && semanticModel.GetOperation(identifier, cancellationToken) is { } reference
                && VariableAccess.IsReferenceTo(reference, local)
                && (VariableAccess.TryGetWrite(reference, out _)
                    || VariableAccess.IsAlias(reference)));
    }

    private static bool IsNotShadowedAtEveryCast(
        SemanticModel semanticModel,
        ILocalSymbol local,
        IEnumerable<ExpressionSyntax> casts)
    {
        return casts.All(cast => semanticModel
            .LookupSymbols(cast.SpanStart, name: local.Name)
            .All(symbol => SymbolEqualityComparer.Default.Equals(symbol, local)));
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
