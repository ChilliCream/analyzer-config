using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace ChilliCream.Analyzers;

internal static class VariableAccess
{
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
                var argumentExpression = reference.Syntax;

                while (argumentExpression.Parent is ParenthesizedExpressionSyntax
                    || argumentExpression.Parent.IsKind(
                        SyntaxKind.SuppressNullableWarningExpression))
                {
                    argumentExpression = argumentExpression.Parent;
                }

                if (argumentExpression.Parent is ArgumentSyntax argumentSyntax
                    && argumentSyntax.RefKindKeyword.Kind() is SyntaxKind.RefKeyword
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
}
