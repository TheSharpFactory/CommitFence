using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Languages.CSharp.Meaning;
using CF.Languages.CSharp.Reader;
using CF.Tests.Meaning.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>Reads the new meaning properties through the analyzer, fact log and artifact applier.</summary>
public sealed class MeaningCoverageTests
{
    private const string _file = "Examples.cs";
    private static string Uses { get; } = """
        using System;
        using System.Collections.Generic;

        namespace Examples;

        internal sealed class Example
        {
            public Example()
            {
                uint count = 5;
                var inferred = 1;
                var parsed = Int32.Parse("1");
                var text = String.Empty;
                var list = new List<int>();
                var qualified = System.Int32.MaxValue;
                var zero = new int();
            }
        }
        """;
    private const string _switches = """
        namespace Examples;

        internal enum Choice
        {
            First
        }

        internal sealed class Example
        {
            public void Run(string text, int? number, Choice choice, long wide)
            {
                switch(text) { case "a": break; default: break; }
                switch(number) { case null: break; }
                switch(choice) { case Choice.First: break; }
                switch(wide) { case 0L: break; }
                Choice? optional = choice;
                switch(optional) { case null: break; }
        #if EXTRA
                switch(text) { case "b": break; }
        #endif
            }
        }
        """;

    private static readonly string[] _extraSymbols = { "EXTRA" };

    /// <summary>Uses retain the written name of each occurrence, including inferred types and unnamed uses.</summary>
    [Fact]
    public void UsageNamesComeFromTheSource()
    {
        var artifacts = Read(Uses);

        AssertUse(artifacts, "System.UInt32", string.Empty, 10);
        AssertUse(artifacts, "System.Int32", "var", 11);
        AssertUse(artifacts, "System.Int32", "Int32", 12);
        AssertUse(artifacts, "System.Int32.Parse", "Parse", 12);
        AssertUse(artifacts, "System.String", "String", 13);
        AssertUse(artifacts, "System.Collections.Generic.List<T>", "List", 14);
        AssertUse(artifacts, "System.Int32", "Int32", 15);
        AssertUse(artifacts, "System.Int32", "var", 16);
        AssertUse(artifacts, "System.Object", string.Empty, 8);

        foreach(var artifact in artifacts)
        {
            if(artifact.Type == "usage" && artifact.Span.StartLine == 16 && Text(artifact, "target") == "System.Int32")
                Assert.Equal("var", Text(artifact, "writtenName"));
        }
    }

    /// <summary>Switches use the compiled expression type and are omitted from meaning rules when uncompiled.</summary>
    [Fact]
    public void SwitchesHaveSectionsAndGoverningKinds()
    {
        var file = new CodeFile(_file, "csharp", _switches);
        var syntax = new CSharpCodeReader().Read(file, _extraSymbols);
        var artifacts = Apply(file, syntax);

        Assert.Equal(6, Switches(syntax).Count);

        var compiled = Switches(artifacts);

        Assert.Equal(5, compiled.Count);
        Assert.Equal(2, compiled[0].FindProperty("sections").Value.Number);
        Assert.Equal("string", Text(compiled[0], "governingKind"));
        Assert.Equal("integer", Text(compiled[1], "governingKind"));
        Assert.Equal("enum", Text(compiled[2], "governingKind"));
        Assert.Equal("integer", Text(compiled[3], "governingKind"));
        Assert.Equal("enum", Text(compiled[4], "governingKind"));
    }

    private static IReadOnlyList<Artifact> Read(string source)
    {
        var file = new CodeFile(_file, "csharp", source);

        return Apply(file, new CSharpCodeReader().Read(file));
    }

    private static IReadOnlyList<Artifact> Apply(CodeFile file, IReadOnlyList<Artifact> syntax)
    {
        var sources = new Dictionary<string, string>(System.StringComparer.Ordinal) { [file.Path] = file.Content };
        var analysis = MeaningCompiler.Analyze("Examples", Path.Combine(TestPaths.Temp, "cf-meaning-coverage"), sources);
        var answers = MeaningCompiler.Answers(analysis);

        return new MeaningApplier(new MeaningIndex(answers)).Apply(file, syntax);
    }

    private static void AssertUse(IReadOnlyList<Artifact> artifacts, string target, string name, int line)
    {
        foreach(var artifact in artifacts)
        {
            if(artifact.Type == "usage" && artifact.Span.StartLine == line && Text(artifact, "target") == target && Text(artifact, "writtenName") == name)
                return;
        }

        Assert.Fail($"Expected {target} written as '{name}' on line {line}.");
    }

    private static List<Artifact> Switches(IReadOnlyList<Artifact> artifacts)
    {
        var switches = new List<Artifact>();

        foreach(var artifact in artifacts)
        {
            if(artifact.Type == "switch-statement")
                switches.Add(artifact);
        }

        return switches;
    }

    private static string Text(Artifact artifact, string property)
    {
        return artifact.FindProperty(property)?.Value.Text;
    }
}