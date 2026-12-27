using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace ChilliCream.CSharp.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed partial class UsePatternVariableAnalyzer : DiagnosticAnalyzer
{
    private const string HelpLinkUri =
        "https://github.com/ChilliCream/analyzer-config/blob/main/docs/rules/CCA0005.md";

    private const string LambdaExpressionMetadataName = "System.Linq.Expressions.LambdaExpression";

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
        context.RegisterCompilationStartAction(AnalyzeCompilationStart);
    }

    private static void AnalyzeCompilationStart(CompilationStartAnalysisContext context)
    {
        var lambdaExpression = context.Compilation
            .GetTypeByMetadataName(LambdaExpressionMetadataName);

        context.RegisterOperationBlockStartAction(
            blockContext => AnalyzeOperationBlockStart(blockContext, lambdaExpression));
    }

    private static void AnalyzeOperationBlockStart(
        OperationBlockStartAnalysisContext context,
        INamedTypeSymbol? lambdaExpression)
    {
        var checks = new ConcurrentQueue<TypeCheck>();

        context.RegisterOperationAction(
            operationContext =>
            {
                if (GetTypeCheck(operationContext, lambdaExpression) is { } check)
                {
                    checks.Enqueue(check);
                }
            },
            OperationKind.IsType,
            OperationKind.IsPattern);
        context.RegisterOperationBlockEndAction(
            blockContext => ReportProvenChecks(blockContext, checks, lambdaExpression));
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
        IEnumerable<TypeCheck> checks,
        INamedTypeSymbol? lambdaExpression)
    {
        var cancellationToken = context.CancellationToken;
        var castsByRoot = new Dictionary<SyntaxNode, ILookup<string, CastExpressionSyntax>>();
        List<(TypeCheck Check, List<CastSite> Proven)> results = [];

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

            if (!castsByRoot.TryGetValue(root.Syntax, out var casts))
            {
                casts = GetCastsByOperand(root.Syntax);
                castsByRoot.Add(root.Syntax, casts);
            }

            var sites = GetCastSites(
                casts[check.Variable.Name],
                check,
                semanticModel,
                lambdaExpression,
                cancellationToken);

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

            results.Add((check, proven));
        }

        var owners = new Dictionary<CastExpressionSyntax, TypeCheck>();

        foreach (var (check, proven) in results)
        {
            foreach (var site in proven)
            {
                if (!owners.TryGetValue(site.Cast, out var owner)
                    || check.Syntax.SpanStart > owner.Syntax.SpanStart)
                {
                    owners[site.Cast] = check;
                }
            }
        }

        foreach (var (check, proven) in results.OrderBy(result => result.Check.Syntax.SpanStart))
        {
            var owned = proven.Where(site => owners[site.Cast] == check).ToList();

            if (owned.Count == 0)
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
                    owned.Select(site => site.Replaced.GetLocation()),
                    check.Variable.Name,
                    typeText));
        }
    }
}
