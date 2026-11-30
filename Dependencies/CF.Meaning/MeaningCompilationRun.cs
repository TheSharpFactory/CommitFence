using System.Collections.Concurrent;
using CF.Analysis.Facts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CF.Meaning;

/// <summary>
/// Collects facts across the syntax trees of one compilation and writes the closing entry when it ends.
/// </summary>
internal sealed class MeaningCompilationRun
{
    private readonly DiagnosticDescriptor _fact;
    private readonly DiagnosticDescriptor _closing;
    private readonly ConcurrentBag<string> _facts = new ConcurrentBag<string>();
    private readonly ConcurrentBag<string> _analyzedTrees = new ConcurrentBag<string>();

    public MeaningCompilationRun(DiagnosticDescriptor fact, DiagnosticDescriptor closing)
    {
        _fact = fact;
        _closing = closing;
    }

    public void ReportFacts(SemanticModelAnalysisContext context)
    {
        _analyzedTrees.Add(context.SemanticModel.SyntaxTree.FilePath);

        foreach(var fact in FactCollector.Collect(context.SemanticModel, context.CancellationToken))
        {
            _facts.Add(fact);
            context.ReportDiagnostic(Diagnostic.Create(_fact, Location.None, fact));
        }
    }

    public void ReportClosing(CompilationAnalysisContext context)
    {
        var assemblyName = context.Compilation.AssemblyName;

        if(assemblyName == null)
            assemblyName = string.Empty;

        var text = ClosingEntry.Create(_facts, assemblyName, _analyzedTrees.Count);

        context.ReportDiagnostic(Diagnostic.Create(_closing, Location.None, text));
    }
}