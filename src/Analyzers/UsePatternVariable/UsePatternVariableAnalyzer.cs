using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace ChilliCream.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class UsePatternVariableAnalyzer : DiagnosticAnalyzer
{
    private const string HelpLinkUri =
        "https://github.com/ChilliCream/analyzer-config/blob/main/docs/rules/CCA0005.md";

    private static readonly DiagnosticDescriptor s_rule = new(
        DiagnosticIds.UsePatternVariable,
        new LocalizableResourceString(
            nameof(Resources.UsePatternVariableTitle),
            Resources.ResourceManager,
            typeof(Resources)),
        new LocalizableResourceString(
            nameof(Resources.UsePatternVariableMessage),
            Resources.ResourceManager,
            typeof(Resources)),
        "Style",
        DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinkUri);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [s_rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationBlockStartAction(AnalyzeOperationBlockStart);
    }

    private static void AnalyzeOperationBlockStart(OperationBlockStartAnalysisContext context)
    {
        var checks = new ConcurrentQueue<TypeCheck>();

        context.RegisterOperationAction(
            operationContext =>
            {
                if (GetTypeCheck(operationContext) is { } check)
                {
                    checks.Enqueue(check);
                }
            },
            OperationKind.IsType,
            OperationKind.IsPattern);
        context.RegisterOperationBlockEndAction(
            blockContext => ReportProvenChecks(blockContext, checks));
    }

    private static ControlFlowGraph? GetFunctionGraph(
        ControlFlowGraph graph,
        SemanticModel semanticModel,
        SyntaxNode root,
        SyntaxNode function,
        CancellationToken cancellationToken)
    {
        var nestedFunctions = function
            .AncestorsAndSelf()
            .TakeWhile(node => node != root)
            .Where(node => node is AnonymousFunctionExpressionSyntax
                or LocalFunctionStatementSyntax)
            .Reverse();

        foreach (var nestedFunction in nestedFunctions)
        {
            var symbol = GetFunctionSymbol(semanticModel, nestedFunction, cancellationToken);

            if (nestedFunction is LocalFunctionStatementSyntax)
            {
                var localFunction = graph.LocalFunctions.FirstOrDefault(
                    candidate => SymbolEqualityComparer.Default.Equals(candidate, symbol));

                if (localFunction is null)
                {
                    return null;
                }

                graph = graph.GetLocalFunctionControlFlowGraph(localFunction, cancellationToken);

                continue;
            }

            var lambda = graph.Blocks
                .SelectMany(basicBlock => basicBlock.GetOperationsAndBranchValue())
                .SelectMany(operation => operation.DescendantsAndSelf())
                .OfType<IFlowAnonymousFunctionOperation>()
                .FirstOrDefault(
                    operation => SymbolEqualityComparer.Default.Equals(operation.Symbol, symbol));

            if (lambda is null)
            {
                return null;
            }

            graph = graph.GetAnonymousFunctionControlFlowGraph(lambda, cancellationToken);
        }

        return graph;
    }

    private static ISymbol? GetFunctionSymbol(
        SemanticModel semanticModel,
        SyntaxNode function,
        CancellationToken cancellationToken)
    {
        return function switch
        {
            AnonymousFunctionExpressionSyntax lambda
                => semanticModel.GetSymbolInfo(lambda, cancellationToken).Symbol,
            LocalFunctionStatementSyntax localFunction
                => semanticModel.GetDeclaredSymbol(localFunction, cancellationToken),
            _ => null
        };
    }

    private static IOperation GetRoot(IOperation operation)
    {
        while (operation.Parent is { } parent)
        {
            operation = parent;
        }

        return operation;
    }

    private static bool IsDeclaredInFunction(
        TypeCheck check,
        SyntaxNode root,
        ISymbol owningSymbol,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        if (check.Variable is not IParameterSymbol parameter)
        {
            return IsDeclaredIn(check.Variable, check.Function);
        }

        var functionSymbol = check.Function == root
            ? owningSymbol
            : GetFunctionSymbol(semanticModel, check.Function, cancellationToken);

        return SymbolEqualityComparer.Default.Equals(parameter.ContainingSymbol, functionSymbol);
    }

    private static void ReportProvenChecks(
        OperationBlockAnalysisContext context,
        IEnumerable<TypeCheck> checks)
    {
        var cancellationToken = context.CancellationToken;

        foreach (var check in checks)
        {
            var block = context.OperationBlocks.FirstOrDefault(
                operationBlock => operationBlock is IMethodBodyOperation
                        or IConstructorBodyOperation
                        or IBlockOperation
                        or IFieldInitializerOperation
                        or IPropertyInitializerOperation
                    && operationBlock.Syntax.SyntaxTree == check.Syntax.SyntaxTree
                    && operationBlock.Syntax.Span.Contains(check.Syntax.Span));

            if (block?.SemanticModel is not { } semanticModel)
            {
                continue;
            }

            var root = GetRoot(block);
            var sites = GetCastSites(semanticModel, root.Syntax, check, cancellationToken);

            if (sites.Count == 0 || VariableAccess.HasAliasOrCapturedWrite(root, check.Variable))
            {
                continue;
            }

            if (VariableAccess.HasWriteAfterDeclaration(root, check.Variable))
            {
                if (!IsDeclaredInFunction(
                    check,
                    root.Syntax,
                    context.OwningSymbol,
                    semanticModel,
                    cancellationToken))
                {
                    continue;
                }

                sites.RemoveAll(site => site.Anchor is AnonymousFunctionExpressionSyntax);

                if (sites.Count == 0)
                {
                    continue;
                }
            }

            var graph = GetFunctionGraph(
                context.GetControlFlowGraph(block),
                semanticModel,
                root.Syntax,
                check.Function,
                cancellationToken);

            if (graph is null)
            {
                continue;
            }

            var proven = TypeCheckFlow.ProveCasts(graph, check, sites, cancellationToken);

            if (proven.Count == 0)
            {
                continue;
            }

            var typeText = check.Syntax is BinaryExpressionSyntax binary
                ? binary.Right.ToString()
                : ((UnaryPatternSyntax)((IsPatternExpressionSyntax)check.Syntax).Pattern)
                    .Pattern
                    .ToString();

            context.ReportDiagnostic(
                Diagnostic.Create(
                    s_rule,
                    check.Syntax.GetLocation(),
                    proven.Select(site => site.Replaced.GetLocation()),
                    check.Variable.Name,
                    typeText));
        }
    }
}
