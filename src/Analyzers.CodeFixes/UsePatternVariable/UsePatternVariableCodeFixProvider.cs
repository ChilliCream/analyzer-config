using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;

namespace ChilliCream.Analyzers;

[ExportCodeFixProvider(
    LanguageNames.CSharp,
    Name = nameof(UsePatternVariableCodeFixProvider)),
    Shared]
public sealed class UsePatternVariableCodeFixProvider : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } =
        [DiagnosticIds.UsePatternVariable];

    public override FixAllProvider GetFixAllProvider()
    {
        return FixAllProvider.Create(FixAllAsync);
    }

    public override Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        foreach (var diagnostic in context.Diagnostics)
        {
            context.RegisterCodeFix(
                CodeAction.Create(
                    Resources.UsePatternVariableCodeFixTitle,
                    cancellationToken => FixAsync(
                        context.Document,
                        [diagnostic],
                        cancellationToken),
                    equivalenceKey: DiagnosticIds.UsePatternVariable),
                diagnostic);
        }

        return Task.CompletedTask;
    }

    private static async Task<Document?> FixAllAsync(
        FixAllContext context,
        Document document,
        ImmutableArray<Diagnostic> diagnostics)
    {
        return await FixAsync(document, diagnostics, context.CancellationToken)
            .ConfigureAwait(false);
    }

    private static async Task<Document> FixAsync(
        Document document,
        IEnumerable<Diagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);

        if (root is null)
        {
            return document;
        }

        List<(SyntaxAnnotation Check, SyntaxAnnotation Cast)> fixes = [];
        List<(SyntaxNode Node, SyntaxAnnotation Annotation)> annotatedNodes = [];

        foreach (var diagnostic in diagnostics.OrderBy(entry => entry.Location.SourceSpan.Start))
        {
            var checkAnnotation = new SyntaxAnnotation();
            var castAnnotation = new SyntaxAnnotation();

            fixes.Add((checkAnnotation, castAnnotation));
            annotatedNodes.Add((
                root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true),
                checkAnnotation));
            annotatedNodes.AddRange(
                diagnostic.AdditionalLocations.Select(
                    location => (
                        root.FindNode(location.SourceSpan, getInnermostNodeForTie: true),
                        castAnnotation)));
        }

        var annotations = annotatedNodes.ToLookup(entry => entry.Node, entry => entry.Annotation);

        document = document.WithSyntaxRoot(
            root.ReplaceNodes(
                annotations.Select(group => group.Key),
                (original, rewritten) => rewritten.WithAdditionalAnnotations(
                    annotations[original])));

        foreach (var (checkAnnotation, castAnnotation) in fixes)
        {
            document = await PatternVariableFix
                .ApplyAsync(document, checkAnnotation, castAnnotation, cancellationToken)
                .ConfigureAwait(false);
        }

        return document;
    }
}
