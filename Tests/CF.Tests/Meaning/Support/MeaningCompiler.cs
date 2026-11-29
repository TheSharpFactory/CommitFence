using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using CF.Core.Code;
using CF.Languages.CSharp.Meaning;
using CF.Meaning;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// Compiles sources in memory and runs the analyzer of CommitFence over them, the way the team's compiler does in a build.
/// </summary>
internal static class MeaningCompiler
{
    private static readonly IReadOnlyList<MetadataReference> _runtime = FindRuntimeReferences();

    /// <summary>
    /// Compiles the sources of one project, which may use the projects given as references. The code must compile: an error
    /// is a mistake of the test.
    /// </summary>
    public static MeaningAnalysis Analyze(string assembly, string treeFolder, IReadOnlyDictionary<string, string> sources, params MeaningAnalysis[] references)
    {
        return AnalyzeWith(assembly, treeFolder, sources, new CompileSettings { References = references });
    }

    /// <summary>
    /// The same, compiled with the preprocessor symbols and options of the settings, as one build of a file that other builds
    /// compile differently.
    /// </summary>
    public static MeaningAnalysis AnalyzeWith(string assembly, string treeFolder, IReadOnlyDictionary<string, string> sources, CompileSettings settings)
    {
        var parse = new CSharpParseOptions(LanguageVersion.Latest, preprocessorSymbols: settings.Symbols);
        var trees = sources.Select(source => CSharpSyntaxTree.ParseText(source.Value, parse, Path.Combine(treeFolder, source.Key))).ToList();
        var metadata = _runtime.Concat(settings.References.Select(reference => reference.Compilation.ToMetadataReference())).ToList();
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable, allowUnsafe: settings.AllowUnsafe);
        var compilation = CSharpCompilation.Create(assembly, trees, metadata, options);
        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString()).ToList();

        if(errors.Count > 0)
            throw new InvalidOperationException("the fixture does not compile: " + string.Join("; ", errors));

        var analyzers = ImmutableArray.Create<DiagnosticAnalyzer>(new MeaningAnalyzer());
        var diagnostics = compilation.WithAnalyzers(analyzers).GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();
        var facts = diagnostics.Where(diagnostic => diagnostic.Id == MeaningAnalyzer.FactRuleId).Select(diagnostic => diagnostic.GetMessage()).ToList();
        var closing = diagnostics.Single(diagnostic => diagnostic.Id == MeaningAnalyzer.ClosingRuleId).GetMessage();

        return new MeaningAnalysis
        {
            Assembly = assembly,
            TreeFolder = treeFolder,
            Sources = sources,
            Compilation = compilation,
            Facts = facts,
            Closing = closing
        };
    }

    /// <summary>
    /// The answers the toolchain would give for these projects: what its reader makes of each log, put together.
    /// </summary>
    public static MeaningAnswers Answers(params MeaningAnalysis[] analyses)
    {
        var units = analyses.Select(analysis => new MeaningFactReader(analysis.TreeFolder).Read(analysis.Facts, new[] { analysis.Closing }, analysis.PartKey, analysis.Sources.Count)).ToList();

        return MeaningAnswerBuilder.Build(units, new List<string>(), analyses.Select(analysis => analysis.Assembly).ToList());
    }

    private static List<MetadataReference> FindRuntimeReferences()
    {
        var platform = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES");

        return platform.Split(Path.PathSeparator).Where(path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal) || Path.GetFileName(path) == "mscorlib.dll" || Path.GetFileName(path) == "netstandard.dll").Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)).ToList();
    }
}