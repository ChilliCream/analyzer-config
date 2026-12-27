using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace ChilliCream.CSharp.Analyzers;

internal static class TypeCheckFlow
{
    public static List<CastSite> ProveCasts(
        ControlFlowGraph graph,
        TypeCheck check,
        List<CastSite> casts,
        CancellationToken cancellationToken)
    {
        var blocks = graph.Blocks;
        var captures = GetCaptures(blocks, check.Variable);
        var anchors = new HashSet<SyntaxNode>(casts.Select(cast => cast.Anchor));
        var anchorOperations = new Dictionary<SyntaxNode, List<(int Block, int Index)>>();
        var operationWrites = new List<SyntaxNode>[blocks.Length][];
        var blockWrites = new bool[blocks.Length];

        foreach (var block in blocks)
        {
            var operations = block.GetOperationsAndBranchValue();
            var writes = new List<SyntaxNode>[operations.Count];

            for (var index = 0; index < operations.Count; index++)
            {
                writes[index] = [];

                foreach (var descendant in operations[index].DescendantsAndSelf())
                {
                    if ((VariableAccess.IsReferenceTo(descendant, check.Variable)
                            || (descendant is IFlowCaptureReferenceOperation reference
                                && captures.Contains(reference.Id)))
                        && VariableAccess.TryGetWrite(descendant, out var effect))
                    {
                        writes[index].Add(effect);
                    }

                    if (anchors.Contains(descendant.Syntax))
                    {
                        AddAnchorOperation(
                            anchorOperations,
                            descendant.Syntax,
                            (block.Ordinal, index));
                    }
                }

                blockWrites[block.Ordinal] |= writes[index].Count > 0;
            }

            operationWrites[block.Ordinal] = writes;
        }

        var inState = GetInState(graph, check, blockWrites, cancellationToken);
        List<CastSite> proven = [];

        foreach (var cast in casts)
        {
            if (IsProven(graph, cast, anchorOperations, operationWrites, inState))
            {
                proven.Add(cast);
            }
        }

        return proven;
    }

    private static void AddAnchorOperation(
        Dictionary<SyntaxNode, List<(int Block, int Index)>> anchorOperations,
        SyntaxNode anchor,
        (int Block, int Index) location)
    {
        if (!anchorOperations.TryGetValue(anchor, out var locations))
        {
            locations = [];
            anchorOperations.Add(anchor, locations);
        }

        if (locations.Count == 0 || locations[locations.Count - 1] != location)
        {
            locations.Add(location);
        }
    }

    private static HashSet<CaptureId> GetCaptures(
        ImmutableArray<BasicBlock> blocks,
        ISymbol variable)
    {
        var captures = new HashSet<CaptureId>();

        foreach (var block in blocks)
        {
            foreach (var operation in block.GetOperationsAndBranchValue())
            {
                foreach (var descendant in operation.DescendantsAndSelf())
                {
                    if (descendant is IFlowCaptureOperation capture
                        && VariableAccess.IsReferenceTo(capture.Value, variable))
                    {
                        captures.Add(capture.Id);
                    }
                }
            }
        }

        return captures;
    }

    private static bool GetExitState(
        BasicBlock source,
        ControlFlowBranch branch,
        TypeCheck check,
        bool[] blockWrites,
        bool[] inState)
    {
        var state = !blockWrites[source.Ordinal] && inState[source.Ordinal];

        if (source.ConditionKind != ControlFlowConditionKind.None
            && source.BranchValue?.Syntax == check.Syntax)
        {
            var checkValue = branch.IsConditionalSuccessor
                == (source.ConditionKind == ControlFlowConditionKind.WhenTrue);

            if (checkValue != check.IsNegated)
            {
                state = true;
            }
        }

        return state && !branch.FinallyRegions.Any(region => HasWriteIn(region, blockWrites));
    }

    private static bool[] GetInState(
        ControlFlowGraph graph,
        TypeCheck check,
        bool[] blockWrites,
        CancellationToken cancellationToken)
    {
        var blocks = graph.Blocks;
        var inState = new bool[blocks.Length];
        var protectedRegions = new ControlFlowRegion?[blocks.Length];
        var protectedRegionWrites = new bool[blocks.Length];

        foreach (var block in blocks)
        {
            inState[block.Ordinal] = block.Kind != BasicBlockKind.Entry;
            protectedRegions[block.Ordinal] = GetProtectedRegion(block);
            protectedRegionWrites[block.Ordinal] = protectedRegions[block.Ordinal] is { } region
                && HasWriteIn(region, blockWrites);
        }

        var changed = true;

        while (changed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            changed = false;

            foreach (var block in blocks)
            {
                if (block.Kind == BasicBlockKind.Entry)
                {
                    continue;
                }

                var state = protectedRegions[block.Ordinal] is not { } protectedRegion
                    || (inState[protectedRegion.FirstBlockOrdinal]
                        && !protectedRegionWrites[block.Ordinal]);

                foreach (var predecessor in block.Predecessors)
                {
                    if (predecessor.Source.IsReachable)
                    {
                        state &= GetExitState(
                            predecessor.Source,
                            predecessor,
                            check,
                            blockWrites,
                            inState);
                    }
                }

                if (state != inState[block.Ordinal])
                {
                    inState[block.Ordinal] = state;
                    changed = true;
                }
            }
        }

        return inState;
    }

    private static ControlFlowRegion? GetProtectedRegion(BasicBlock block)
    {
        for (var region = block.EnclosingRegion;
            region?.FirstBlockOrdinal == block.Ordinal;
            region = region.EnclosingRegion)
        {
            if (region.Kind is ControlFlowRegionKind.Catch
                or ControlFlowRegionKind.Filter
                or ControlFlowRegionKind.Finally)
            {
                var handled = region.EnclosingRegion!;

                while (handled.Kind is not (ControlFlowRegionKind.TryAndCatch
                    or ControlFlowRegionKind.TryAndFinally))
                {
                    handled = handled.EnclosingRegion!;
                }

                return handled.NestedRegions.First(
                    nested => nested.Kind == ControlFlowRegionKind.Try);
            }
        }

        return null;
    }

    private static bool HasWriteIn(ControlFlowRegion region, bool[] blockWrites)
    {
        for (var ordinal = region.FirstBlockOrdinal; ordinal <= region.LastBlockOrdinal; ordinal++)
        {
            if (blockWrites[ordinal])
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsProven(
        ControlFlowGraph graph,
        CastSite cast,
        Dictionary<SyntaxNode, List<(int Block, int Index)>> anchorOperations,
        List<SyntaxNode>[][] operationWrites,
        bool[] inState)
    {
        if (!anchorOperations.TryGetValue(cast.Anchor, out var locations))
        {
            return false;
        }

        foreach (var (block, index) in locations)
        {
            var writes = operationWrites[block];

            if (!graph.Blocks[block].IsReachable || !inState[block])
            {
                return false;
            }

            for (var earlier = 0; earlier < index; earlier++)
            {
                if (writes[earlier].Count > 0)
                {
                    return false;
                }
            }

            foreach (var effect in writes[index])
            {
                if (effect.Span.End <= cast.Anchor.SpanStart)
                {
                    return false;
                }
            }
        }

        return true;
    }
}
