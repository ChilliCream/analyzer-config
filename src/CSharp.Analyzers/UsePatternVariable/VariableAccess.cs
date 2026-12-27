using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace ChilliCream.CSharp.Analyzers;

public static class VariableAccess
{
    public static bool CanRunAgainByJump(SyntaxNode node)
    {
        var statementList = node
            .Ancestors()
            .FirstOrDefault(ancestor => ancestor is BlockSyntax
                or SwitchSectionSyntax
                or CompilationUnitSyntax);

        return statementList switch
        {
            BlockSyntax block => HasJumpToLabel(block, block.Statements),
            SwitchSectionSyntax { Parent: SwitchStatementSyntax switchStatement }
                => HasJumpToLabel(
                        switchStatement,
                        switchStatement.Sections.SelectMany(section => section.Statements))
                    || switchStatement
                        .DescendantNodes()
                        .OfType<GotoStatementSyntax>()
                        .Any(jump => jump.Kind() is SyntaxKind.GotoCaseStatement
                                or SyntaxKind.GotoDefaultStatement
                            && jump.FirstAncestorOrSelf<SwitchStatementSyntax>()
                                == switchStatement),
            CompilationUnitSyntax compilationUnit => HasJumpToLabel(
                compilationUnit,
                compilationUnit.Members
                    .OfType<GlobalStatementSyntax>()
                    .Select(member => member.Statement)),
            _ => false
        };
    }

    public static bool HasAliasOrCapturedWrite(IOperation block, ISymbol variable)
    {
        var declaration = variable.DeclaringSyntaxReferences.FirstOrDefault();

        foreach (var descendant in block.Descendants())
        {
            if (IsReferenceTo(descendant, variable)
                && (IsAlias(descendant)
                    || (IsWriteAfterDeclaration(descendant)
                        && IsInCapturingFunction(descendant, declaration))))
            {
                return true;
            }
        }

        return false;
    }

    public static bool HasWriteAfterDeclaration(IOperation block, ISymbol variable)
    {
        return (variable is ILocalSymbol local
                && local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax()
                    is { } declaration
                && CanRunAgainByJump(declaration))
            || block
                .Descendants()
                .Any(descendant => IsReferenceTo(descendant, variable)
                    && IsWriteAfterDeclaration(descendant));
    }

    public static bool IsAlias(IOperation reference)
    {
        if (GetArgumentRefKind(reference) == SyntaxKind.RefKeyword)
        {
            return true;
        }

        return reference.Parent switch
        {
            IArgumentOperation { Parameter.RefKind: RefKind.Ref } argument
                => argument.Value == reference,
            ISimpleAssignmentOperation { IsRef: true } assignment
                => assignment.Value == reference,
            IVariableInitializerOperation initializer
                => initializer.Parent is IVariableDeclaratorOperation { Symbol.IsRef: true },
            IAddressOfOperation or IConditionalOperation { IsRef: true } => true,
            { Kind: OperationKind.None or OperationKind.Invalid } => true,
            _ => false
        };
    }

    public static bool IsInCapturingFunction(IOperation reference, SyntaxReference? declaration)
    {
        for (var operation = reference.Parent; operation is not null; operation = operation.Parent)
        {
            if (operation is IAnonymousFunctionOperation or ILocalFunctionOperation
                && (declaration is null
                    || declaration.SyntaxTree != operation.Syntax.SyntaxTree
                    || !operation.Syntax.Span.Contains(declaration.Span)))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsReferenceTo(IOperation operation, ISymbol variable)
    {
        return operation switch
        {
            ILocalReferenceOperation reference
                => SymbolEqualityComparer.Default.Equals(reference.Local, variable),
            IParameterReferenceOperation reference
                => SymbolEqualityComparer.Default.Equals(reference.Parameter, variable),
            _ => false
        };
    }

    public static bool TryGetWrite(IOperation reference, out SyntaxNode effect)
    {
        var current = reference;

        while (current.Parent is IDeclarationExpressionOperation
            or ITupleOperation
            or IConversionOperation)
        {
            current = current.Parent;
        }

        switch (current.Parent)
        {
            case ISimpleAssignmentOperation assignment when assignment.Target == current:
            case ICompoundAssignmentOperation compound when compound.Target == current:
            case ICoalesceAssignmentOperation coalesce when coalesce.Target == current:
            case IDeconstructionAssignmentOperation deconstruction
                when deconstruction.Target == current:
            case IIncrementOrDecrementOperation increment when increment.Target == current:
                effect = current.Parent.Syntax;

                return true;

            case IArgumentOperation
            {
                Parameter.RefKind: RefKind.Out or RefKind.Ref,
                Parent: { } call
            } argument when argument.Value == current:
                effect = call.Syntax;

                return true;

            default:
                if (GetArgumentRefKind(reference) is SyntaxKind.RefKeyword
                        or SyntaxKind.OutKeyword
                    && reference.Parent is { } parent
                    && parent is not IFlowCaptureOperation)
                {
                    effect = parent.Syntax;

                    return true;
                }

                effect = null!;

                return false;
        }
    }

    private static SyntaxKind GetArgumentRefKind(IOperation reference)
    {
        var expression = reference.Syntax;

        while (expression.Parent is ParenthesizedExpressionSyntax
            || expression.Parent.IsKind(SyntaxKind.SuppressNullableWarningExpression))
        {
            expression = expression.Parent;
        }

        return expression.Parent is ArgumentSyntax argument
            ? argument.RefKindKeyword.Kind()
            : SyntaxKind.None;
    }

    private static bool HasJumpToLabel(SyntaxNode scope, IEnumerable<StatementSyntax> statements)
    {
        var labels = new HashSet<string>();

        foreach (var statement in statements)
        {
            for (var current = statement;
                current is LabeledStatementSyntax labeled;
                current = labeled.Statement)
            {
                labels.Add(labeled.Identifier.ValueText);
            }
        }

        return labels.Count > 0
            && scope
                .DescendantNodes()
                .OfType<GotoStatementSyntax>()
                .Any(jump => jump.IsKind(SyntaxKind.GotoStatement)
                    && jump.Expression is IdentifierNameSyntax label
                    && labels.Contains(label.Identifier.ValueText));
    }

    private static bool IsWriteAfterDeclaration(IOperation reference)
    {
        return reference is not ILocalReferenceOperation { IsDeclaration: true }
            && TryGetWrite(reference, out _);
    }
}
