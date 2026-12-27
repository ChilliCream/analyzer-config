using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;

namespace ChilliCream.CSharp.Analyzers;

internal static class BasicBlockExtensions
{
    extension(BasicBlock block)
    {
        public List<IOperation> GetOperationsAndBranchValue()
        {
            List<IOperation> operations = [.. block.Operations];

            if (block.BranchValue is { } branchValue)
            {
                operations.Add(branchValue);
            }

            return operations;
        }
    }
}
