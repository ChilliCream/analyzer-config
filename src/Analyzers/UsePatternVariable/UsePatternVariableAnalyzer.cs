using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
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

    private static IOperation GetRoot(IOperation operation)
    {
        while (operation.Parent is { } parent)
        {
            operation = parent;
        }

        return operation;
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

            var sites = GetCastSites(
                semanticModel,
                GetRoot(block).Syntax,
                check,
                cancellationToken);

            if (sites.Count == 0)
            {
                continue;
            }

            var proven = TypeCheckFlow.ProveCasts(
                context.GetControlFlowGraph(block),
                check,
                sites,
                cancellationToken);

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
