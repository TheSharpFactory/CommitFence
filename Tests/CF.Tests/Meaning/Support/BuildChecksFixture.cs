using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CF.Core.Code;
using CF.Languages.CSharp.Meaning;
using CF.Languages.CSharp.Reader;
using Xunit;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// Reads files the way a review does and puts what the build says on their artifacts: the syntax of each file, the
/// facts of the analyzer for the sources compiled together, and the applier between them.
/// </summary>
internal static class BuildChecksFixture
{
    private static string TreeName { get; } = "cf-meaning-build-checks";

    /// <summary>The artifacts of one file after the build answered, for sources compiled with no symbol defined.</summary>
    public static IReadOnlyList<Artifact> Read(string path, string source)
    {
        return Read(new Dictionary<string, string>(StringComparer.Ordinal) { [path] = source }, path, new CompileSettings());
    }

    /// <summary>
    /// The artifacts of the file at path, read with the symbols of the settings, after a build with those settings
    /// compiled all the sources.
    /// </summary>
    public static IReadOnlyList<Artifact> Read(IReadOnlyDictionary<string, string> sources, string path, CompileSettings build)
    {
        var analysis = MeaningCompiler.AnalyzeWith("Examples", Path.Combine(TestPaths.Temp, TreeName), sources, build);

        return Read(sources, path, new MeaningAnalysis[] { analysis }, Array.Empty<string>());
    }

    /// <summary>
    /// The artifacts of the file at path, read with the symbols given (as the review reads it) and judged by the answers of
    /// every build.
    /// </summary>
    public static IReadOnlyList<Artifact> Read(IReadOnlyDictionary<string, string> sources, string path, IReadOnlyList<MeaningAnalysis> builds, IReadOnlyList<string> readSymbols)
    {
        var file = new CodeFile(path, "csharp", sources[path]);
        var syntax = new CSharpCodeReader().Read(file, readSymbols);
        var answers = MeaningCompiler.Answers(builds.ToArray());

        return new MeaningApplier(new MeaningIndex(answers)).Apply(file, syntax);
    }

    /// <summary>The artifacts of one type, in the order of the file.</summary>
    public static List<Artifact> OfType(IReadOnlyList<Artifact> artifacts, string type)
    {
        var found = new List<Artifact>();

        foreach(var artifact in artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, type) == 0)
                found.Add(artifact);
        }

        return found;
    }

    /// <summary>The constructs of one kind, in the order of the file.</summary>
    public static List<Artifact> Constructs(IReadOnlyList<Artifact> artifacts, string kind)
    {
        var found = new List<Artifact>();

        foreach(var artifact in OfType(artifacts, "construct"))
        {
            if(string.CompareOrdinal(Text(artifact, "kind"), kind) == 0)
                found.Add(artifact);
        }

        return found;
    }

    /// <summary>The one call on a line whose target contains the given part.</summary>
    public static Artifact CallAt(IReadOnlyList<Artifact> artifacts, int line, string targetPart)
    {
        var matches = new List<Artifact>();

        foreach(var usage in OfType(artifacts, "usage"))
        {
            if(usage.Span.StartLine != line || !Flag(usage, "isCall"))
                continue;

            if(Text(usage, "target").Contains(targetPart, StringComparison.Ordinal))
                matches.Add(usage);
        }

        return Assert.Single(matches);
    }

    /// <summary>The text of one property of every artifact, in their order.</summary>
    public static List<string> Texts(IReadOnlyList<Artifact> artifacts, string name)
    {
        var values = new List<string>(artifacts.Count);

        foreach(var artifact in artifacts)
        {
            values.Add(Text(artifact, name));
        }

        return values;
    }

    /// <summary>The text of a property the artifact must have.</summary>
    public static string Text(Artifact artifact, string name)
    {
        var property = artifact.FindProperty(name);

        Assert.NotNull(property);
        return property.Value.Text;
    }

    /// <summary>The flag of a property the artifact must have.</summary>
    public static bool Flag(Artifact artifact, string name)
    {
        var property = artifact.FindProperty(name);

        Assert.NotNull(property);
        return property.Value.Flag;
    }
}