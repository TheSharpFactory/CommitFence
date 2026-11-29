using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CF.Meaning;

/// <summary>
/// The analyzer of CommitFence that the team's own compiler loads during a review's build.
/// </summary>
/// <remarks>
/// It holds no rules and no settings: for the project being compiled it reports what every name refers to and what
/// every declaration is, each as a note in the compiler's own log, and closes the log with a count and a checksum so
/// that a log that was cut short is recognised. It writes no file.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MeaningAnalyzer : DiagnosticAnalyzer
{
    // Not configurable: the repository's settings can neither switch these notes off one by one nor raise them to errors.
    private static readonly DiagnosticDescriptor _fact = new DiagnosticDescriptor(
        "CFM001",
        "CommitFence fact",
        "{0}",
        "CommitFence",
        DiagnosticSeverity.Info,
        true,
        customTags: new string[] { WellKnownDiagnosticTags.NotConfigurable });

    private static readonly DiagnosticDescriptor _closing = new DiagnosticDescriptor(
        "CFM999",
        "CommitFence facts complete",
        "{0}",
        "CommitFence",
        DiagnosticSeverity.Info,
        true,
        customTags: new string[] { WellKnownDiagnosticTags.NotConfigurable, WellKnownDiagnosticTags.CompilationEnd });

    /// <summary>
    /// The rule id of every fact. The compiler's own log carries it; CommitFence reads it.
    /// </summary>
    public static string FactRuleId
    {
        get { return _fact.Id; }
    }

    /// <summary>
    /// The rule id of the closing entry.
    /// </summary>
    public static string ClosingRuleId
    {
        get { return _closing.Id; }
    }

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics
    {
        get { return ImmutableArray.Create(_fact, _closing); }
    }

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.RegisterCompilationStartAction(StartCompilation);
    }

    private static void StartCompilation(CompilationStartAnalysisContext start)
    {
        var run = new MeaningCompilationRun(_fact, _closing);

        start.RegisterSemanticModelAction(run.ReportFacts);
        start.RegisterCompilationEndAction(run.ReportClosing);
    }
}