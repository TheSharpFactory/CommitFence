using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using CF.Core.Code;
using CF.Core.Texts;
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
    private static readonly List<MetadataReference> _runtime = FindRuntimeReferences();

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
        var trees = new List<SyntaxTree>(sources.Count);
        var metadata = new List<MetadataReference>(_runtime);

        foreach(var source in sources)
        {
            trees.Add(CSharpSyntaxTree.ParseText(source.Value, parse, Path.Combine(treeFolder, source.Key)));
        }

        foreach(var reference in settings.References)
        {
            metadata.Add(reference.Compilation.ToMetadataReference());
        }

        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable, allowUnsafe: settings.AllowUnsafe);
        var compilation = CSharpCompilation.Create(assembly, trees, metadata, options);
        var errors = CompilationErrors(compilation);

        if(errors.Count > 0)
            throw new InvalidOperationException("the fixture does not compile: " + string.Join("; ", errors));

        var analyzers = ImmutableArray.Create<DiagnosticAnalyzer>(new MeaningAnalyzer());
        var diagnostics = compilation.WithAnalyzers(analyzers).GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();
        var facts = new List<string>();
        var closing = (Diagnostic)null;

        foreach(var diagnostic in diagnostics)
        {
            if(string.CompareOrdinal(diagnostic.Id, MeaningAnalyzer.FactRuleId) == 0)
                facts.Add(diagnostic.GetMessage());

            if(string.CompareOrdinal(diagnostic.Id, MeaningAnalyzer.ClosingRuleId) != 0)
                continue;

            if(closing != null)
                throw new InvalidOperationException("The meaning analyzer wrote more than one closing entry.");

            closing = diagnostic;
        }

        if(closing == null)
            throw new InvalidOperationException("The meaning analyzer wrote no closing entry.");

        return new MeaningAnalysis
        {
            Assembly = assembly,
            TreeFolder = treeFolder,
            Sources = sources,
            Compilation = compilation,
            Facts = facts,
            Closing = closing.GetMessage()
        };
    }

    /// <summary>
    /// The answers the toolchain would give for these projects: what its reader makes of each log, put together.
    /// </summary>
    public static MeaningAnswers Answers(params MeaningAnalysis[] analyses)
    {
        var units = new List<UnitFacts>(analyses.Length);
        var assemblies = new List<string>(analyses.Length);

        foreach(var analysis in analyses)
        {
            var reader = new MeaningFactReader(analysis.TreeFolder);

            units.Add(reader.Read(analysis.Facts, new string[] { analysis.Closing }, analysis.PartKey, analysis.Sources.Count));
            assemblies.Add(analysis.Assembly);
        }

        return MeaningAnswerBuilder.Build(units, new List<string>(), new List<string>(), assemblies);
    }

    private static List<string> CompilationErrors(CSharpCompilation compilation)
    {
        var errors = new List<string>();

        foreach(var diagnostic in compilation.GetDiagnostics())
        {
            if(diagnostic.Severity == DiagnosticSeverity.Error)
                errors.Add(diagnostic.ToString());
        }

        return errors;
    }

    private static List<MetadataReference> FindRuntimeReferences()
    {
        var platform = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES");
        var references = new List<MetadataReference>();

        foreach(var path in TextPieces.PiecesOf(platform.AsSpan(), Path.PathSeparator))
        {
            var name = Path.GetFileName(path.AsSpan());

            if(name.StartsWith("System.", StringComparison.Ordinal) || name.SequenceEqual("mscorlib.dll") || name.SequenceEqual("netstandard.dll"))
                references.Add(MetadataReference.CreateFromFile(path));
        }

        return references;
    }
}