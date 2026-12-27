using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ChilliCream.CSharp.Analyzers;

public sealed partial class UsePatternVariableAnalyzer
{
    private static bool DerivesFrom(ITypeSymbol type, INamedTypeSymbol baseType)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, baseType))
            {
                return true;
            }
        }

        return false;
    }

    private static SyntaxNode? GetAnchor(IOperation cast, SyntaxNode function)
    {
        var anchor = cast.Syntax;

        for (var operation = cast.Parent; operation is not null; operation = operation.Parent)
        {
            if (operation.Syntax == function)
            {
                return anchor;
            }

            switch (operation)
            {
                case IAnonymousFunctionOperation
                {
                    Syntax: AnonymousFunctionExpressionSyntax lambda
                }:
                    anchor = lambda;
                    break;

                case IAnonymousFunctionOperation or ILocalFunctionOperation:
                    return null;
            }
        }

        return null;
    }

    private static ILookup<string, CastExpressionSyntax> GetCastsByOperand(SyntaxNode root)
    {
        return root
            .DescendantNodes()
            .OfType<CastExpressionSyntax>()
            .Select(cast => (Cast: cast, Operand: cast.Expression.WalkDownParentheses()))
            .Where(pair => pair.Operand is IdentifierNameSyntax)
            .ToLookup(
                pair => ((IdentifierNameSyntax)pair.Operand).Identifier.ValueText,
                pair => pair.Cast);
    }

    private static List<CastSite> GetCastSites(
        IEnumerable<CastExpressionSyntax> casts,
        TypeCheck check,
        SemanticModel semanticModel,
        INamedTypeSymbol? lambdaExpression,
        CancellationToken cancellationToken)
    {
        List<CastSite> sites = [];

        foreach (var cast in casts)
        {
            if (cast.SpanStart < check.Syntax.Span.End
                || !IsInScope(cast, check.ScopeNode)
                || IsIde0020Initializer(cast))
            {
                continue;
            }

            if (cast.Type is NullableTypeSyntax
                || semanticModel.GetOperation(cast, cancellationToken)
                    is not IConversionOperation { Type: { } castType } conversion
                || GetExpressionTrees(conversion, lambdaExpression).Any(
                    tree => !tree.Syntax.Span.Contains(check.Syntax.Span))
                || !VariableAccess.IsReferenceTo(conversion.Operand, check.Variable)
                || !SymbolEqualityComparer.IncludeNullability.Equals(
                    castType.WithNullableAnnotation(NullableAnnotation.NotAnnotated),
                    check.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)))
            {
                continue;
            }

            var kind = conversion.GetConversion();

            if (!(kind.IsReference || kind.IsUnboxing || kind.IsIdentity)
                || kind.IsUserDefined
                || kind.IsDynamic)
            {
                continue;
            }

            var replaced = cast.WalkUpParentheses();

            if (!replaced.HasComment(replaced.Span)
                && !replaced.HasDirective(replaced.Span)
                && GetAnchor(conversion, check.Function) is { } anchor)
            {
                sites.Add(new CastSite(cast, replaced, anchor));
            }
        }

        return sites;
    }

    private static IEnumerable<IAnonymousFunctionOperation> GetExpressionTrees(
        IOperation operation,
        INamedTypeSymbol? lambdaExpression)
    {
        for (var ancestor = operation.Parent; ancestor is not null; ancestor = ancestor.Parent)
        {
            if (ancestor is not IAnonymousFunctionOperation
                {
                    Parent: IConversionOperation conversion
                } function)
            {
                continue;
            }

            if (lambdaExpression is null
                || (conversion.Type is { } conversionType
                    && DerivesFrom(conversionType, lambdaExpression)))
            {
                yield return function;
            }
        }
    }

    private static SyntaxNode GetFunction(SyntaxNode node, SyntaxNode block)
    {
        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor == block)
            {
                break;
            }

            if (ancestor is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                return ancestor;
            }
        }

        return block;
    }

    private static CastExpressionSyntax? GetIde0020Cast(BinaryExpressionSyntax isExpression)
    {
        if (isExpression.Parent is not IfStatementSyntax { Statement: BlockSyntax block })
        {
            return null;
        }

        if (block.Statements.FirstOrDefault() is TryStatementSyntax tryStatement)
        {
            block = tryStatement.Block;
        }

        if (block.Statements.FirstOrDefault() is not LocalDeclarationStatementSyntax
            {
                Declaration.Variables: { Count: 1 } variables
            }
            || variables[0].Initializer?.Value.WalkDownParentheses()
                is not CastExpressionSyntax cast
            || !SyntaxFactory.AreEquivalent(
                isExpression.Left.WalkDownParentheses(),
                cast.Expression.WalkDownParentheses(),
                topLevel: false)
            || !SyntaxFactory.AreEquivalent(isExpression.Right, cast.Type, topLevel: false))
        {
            return null;
        }

        return cast;
    }

    private static SyntaxNode? GetScopeNode(ExpressionSyntax check)
    {
        for (SyntaxNode? node = check; node is not null; node = node.Parent)
        {
            if (node is StatementSyntax
                    or SwitchExpressionArmSyntax
                    or ArrowExpressionClauseSyntax
                    or EqualsValueClauseSyntax
                || node.Parent is AnonymousFunctionExpressionSyntax)
            {
                return node;
            }

            if (node is not (ExpressionSyntax
                or ArgumentSyntax
                or ArgumentListSyntax
                or BracketedArgumentListSyntax
                or InterpolationSyntax
                or AnonymousObjectMemberDeclaratorSyntax
                or ExpressionElementSyntax
                or SpreadElementSyntax
                or WhenClauseSyntax { Parent: SwitchExpressionArmSyntax }))
            {
                return null;
            }
        }

        return null;
    }

    private static TypeCheck? GetTypeCheck(
        OperationAnalysisContext context,
        INamedTypeSymbol? lambdaExpression)
    {
        ExpressionSyntax syntax;
        IOperation value;
        ITypeSymbol type;
        bool isNegated;

        switch (context.Operation)
        {
            case IIsTypeOperation { Syntax: BinaryExpressionSyntax binary } isType:
                (syntax, value, type, isNegated) =
                    (binary, isType.ValueOperand, isType.TypeOperand, false);
                break;

            case IIsPatternOperation
            {
                Syntax: IsPatternExpressionSyntax
                {
                    Pattern: UnaryPatternSyntax
                    {
                        Pattern: TypePatternSyntax or ConstantPatternSyntax
                    }
                } isPatternExpression,
                Pattern: INegatedPatternOperation { Pattern: ITypePatternOperation typePattern }
            } isPattern:
                (syntax, value, type, isNegated) =
                    (isPatternExpression, isPattern.Value, typePattern.MatchedType, true);
                break;

            default:
                return null;
        }

        if (syntax.SyntaxTree.Options is not CSharpParseOptions
            {
                LanguageVersion: >= LanguageVersion.CSharp7
            })
        {
            return null;
        }

        var block = GetRoot(context.Operation).Syntax;
        ISymbol variable;
        ITypeSymbol variableType;

        switch (value)
        {
            case ILocalReferenceOperation { Local: { IsRef: false, IsConst: false } local }
                when IsDeclaredIn(local, block):
                (variable, variableType) = (local, local.Type);
                break;

            case IParameterReferenceOperation { Parameter.RefKind: RefKind.None } reference
                when SymbolEqualityComparer.Default.Equals(
                        reference.Parameter.ContainingSymbol,
                        context.ContainingSymbol)
                    || IsDeclaredIn(reference.Parameter, block):
                (variable, variableType) = (reference.Parameter, reference.Parameter.Type);
                break;

            default:
                return null;
        }

        if (!variableType.IsReferenceType || !IsStableType(type))
        {
            return null;
        }

        var scopeNode = GetScopeNode(syntax);
        var function = GetFunction(syntax, block);

        if (scopeNode is null)
        {
            return null;
        }

        if (syntax is BinaryExpressionSyntax isExpression
            && GetIde0020Cast(isExpression) is not null)
        {
            return null;
        }

        if (GetExpressionTrees(context.Operation, lambdaExpression).Any())
        {
            return null;
        }

        return new TypeCheck(syntax, variable, type, isNegated, scopeNode, function);
    }

    private static bool IsDeclaredIn(ISymbol symbol, SyntaxNode block)
    {
        return symbol.DeclaringSyntaxReferences.FirstOrDefault() is { } reference
            && reference.SyntaxTree == block.SyntaxTree
            && block.Span.Contains(reference.Span);
    }

    private static bool IsIde0020Initializer(CastExpressionSyntax cast)
    {
        if (cast.WalkUpParentheses().Parent is not EqualsValueClauseSyntax
            {
                Parent: VariableDeclaratorSyntax
                {
                    Parent: VariableDeclarationSyntax
                    {
                        Parent: LocalDeclarationStatementSyntax { Parent: BlockSyntax block }
                    }
                }
            })
        {
            return false;
        }

        var ifStatement = block.Parent switch
        {
            IfStatementSyntax statement => statement,
            TryStatementSyntax { Parent: BlockSyntax { Parent: IfStatementSyntax statement } }
                => statement,
            _ => null
        };

        return ifStatement?.Condition is BinaryExpressionSyntax isExpression
            && isExpression.IsKind(SyntaxKind.IsExpression)
            && GetIde0020Cast(isExpression) == cast;
    }

    private static bool IsInScope(CastExpressionSyntax cast, SyntaxNode scopeNode)
    {
        if (scopeNode.Span.Contains(cast.Span))
        {
            return true;
        }

        if (scopeNode is not IfStatementSyntax ifStatement)
        {
            return false;
        }

        var statements = ifStatement.Parent switch
        {
            BlockSyntax parentBlock => parentBlock.Statements,
            SwitchSectionSyntax section => section.Statements,
            _ => default
        };

        return statements
            .Skip(statements.IndexOf(ifStatement) + 1)
            .Any(statement => statement.Span.Contains(cast.Span));
    }

    private static bool IsStableType(ITypeSymbol type)
    {
        if (type.TypeKind == TypeKind.Dynamic
            || type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            return false;
        }

        return type.IsReferenceType
            || type.TypeKind == TypeKind.Enum
            || (type.TypeKind == TypeKind.Struct
                && (type.IsReadOnly
                    || type.SpecialType is SpecialType.System_Boolean
                        or SpecialType.System_Char
                        or SpecialType.System_SByte
                        or SpecialType.System_Byte
                        or SpecialType.System_Int16
                        or SpecialType.System_UInt16
                        or SpecialType.System_Int32
                        or SpecialType.System_UInt32
                        or SpecialType.System_Int64
                        or SpecialType.System_UInt64
                        or SpecialType.System_Decimal
                        or SpecialType.System_Single
                        or SpecialType.System_Double
                        or SpecialType.System_IntPtr
                        or SpecialType.System_UIntPtr
                        or SpecialType.System_DateTime));
    }
}
