using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Core.Code;
using CF.Core.Ports;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// A library and a consumer reviewed more than once, with everything the key of the kept evidence is made of open to
/// change between the runs.
/// </summary>
internal sealed class KeptEvidenceScenario : IDisposable
{
    private readonly FakeBuildFixture _fixture;
    private readonly Dictionary<string, string> _assemblies = new Dictionary<string, string>(StringComparer.Ordinal) { ["Library"] = "library surface", ["Consumer"] = "consumer surface" };
    private string _nullable = "enable";
    private bool _hasRuleSet;

    public KeptEvidenceScenario()
    {
        var library = Project("Library", "net9.0", "Library/Greeter.cs");
        var consumer = Project("Consumer", "net9.0", "Consumer/Use.cs", "Library");

        _fixture = new FakeBuildFixture(TreeFiles.NoRules, library, consumer);
        _fixture.Dotnet.BuildAnswerFor = Answer;
        _fixture.Dotnet.ManifestAdditions = ManifestOf;
        _fixture.Dotnet.LogIsAsked = AsksForLog;
        _fixture.Dotnet.ManifestIsClosed = ClosesManifest;
        TreeFiles.Write(_fixture.Tree, "Consumer/.editorconfig", "root = true\n");
        TreeFiles.Write(_fixture.Tree, "Consumer/rules.txt", "rules for an analyzer\n");
        TreeFiles.Write(_fixture.Tree, "Consumer/obj/Generated.cs", "namespace N;\n");
        Answers["Consumer"] = new BuildAnswer(0, new SarifLogText().Rule("IDE0044", "suggestion", false).Result("IDE0044", "warning", "Make field readonly.", new SarifResultPlace(_fixture.FullPath("Consumer/Use.cs"), 3, 5)).Closing("Consumer", 1).ToString());
    }

    public HashSet<string> Skipped { get; } = new HashSet<string>(StringComparer.Ordinal);

    public HashSet<string> LogElsewhere { get; } = new HashSet<string>(StringComparer.Ordinal);

    public HashSet<string> CutShort { get; } = new HashSet<string>(StringComparer.Ordinal);

    public Dictionary<string, BuildAnswer> Answers { get; } = new Dictionary<string, BuildAnswer>(StringComparer.Ordinal);

    public List<KeptBuildCall> Calls { get; } = new List<KeptBuildCall>();

    public ToolchainResult Run(string changedFile)
    {
        return _fixture.RunToolchain(ReviewHarness.Changed(changedFile));
    }

    public ToolchainResult Run(IFileSystem fileSystem, string changedFile)
    {
        return _fixture.RunToolchain(fileSystem, ReviewHarness.Changed(changedFile));
    }

    public BuildAnswer CompileError(string file)
    {
        var log = new SarifLogText().Rule("CS0103", "error", true).Result("CS0103", "error", "The name 'missing' does not exist in the current context.", new SarifResultPlace(_fixture.FullPath(file), 7, 5)).Closing("Consumer", 1);

        return new BuildAnswer(1, log.ToString());
    }

    /// <summary>
    /// Changes one thing the compile reads and returns the file system the next run reads through.
    /// </summary>
    public IFileSystem Change(string change)
    {
        if(string.CompareOrdinal(change, "the analyzer version") == 0)
            return new AnalyzerSwappedFileSystem();

        if(string.CompareOrdinal(change, "a source") == 0)
        {
            TreeFiles.Write(_fixture.Tree, "Consumer/Use.cs", "namespace N;\n\npublic class Other\n{\n}\n");
        }
        else if(string.CompareOrdinal(change, "a reference") == 0)
        {
            _assemblies["Library"] = "library with a new public type";
        }
        else if(string.CompareOrdinal(change, "a source a target adds before the compile") == 0)
        {
            TreeFiles.Write(_fixture.Tree, "Consumer/obj/Generated.cs", "namespace N;\n\npublic class Generated\n{\n}\n");
        }
        else if(string.CompareOrdinal(change, "an option") == 0)
        {
            TreeFiles.Write(_fixture.Tree, "Consumer/.editorconfig", "root = true\n\n[*.cs]\ndotnet_diagnostic.IDE0044.severity = warning\n");
        }
        else if(string.CompareOrdinal(change, "a file given to an analyzer") == 0)
        {
            TreeFiles.Write(_fixture.Tree, "Consumer/rules.txt", "other rules for an analyzer\n");
        }
        else if(string.CompareOrdinal(change, "a rule set") == 0)
        {
            _hasRuleSet = true;
        }
        else if(string.CompareOrdinal(change, "a property the compiler reads") == 0)
        {
            _nullable = "disable";
        }
        else if(string.CompareOrdinal(change, "the framework") == 0)
        {
            _fixture.Dotnet.Replace(Project("Consumer", "net11.0", "Consumer/Use.cs", "Library"));
        }
        else if(string.CompareOrdinal(change, "the compiler version") == 0)
        {
            _fixture.Dotnet.VersionAnswer = new ProcessResult(0, "11.0.200\n", string.Empty);
        }

        return new SystemFileSystem();
    }

    /// <summary>
    /// Spoils what was kept, the way a crash, a full disk or a hand would.
    /// </summary>
    public void Damage(string damage)
    {
        foreach(var path in Directory.GetFiles(Path.Combine(_fixture.Data, "csharp", "evidence"), "*", SearchOption.AllDirectories))
        {
            if(string.CompareOrdinal(damage, "unreadable log") == 0 && path.EndsWith(".sarif", StringComparison.Ordinal))
            {
                File.WriteAllText(path, "{ not a log");
            }
            else if(string.CompareOrdinal(damage, "log without its closing entry") == 0 && path.EndsWith(".sarif", StringComparison.Ordinal))
            {
                File.WriteAllText(path, new SarifLogText().ToString());
            }
            else if(string.CompareOrdinal(damage, "a kept log whose bytes changed") == 0 && path.EndsWith(".sarif", StringComparison.Ordinal))
            {
                File.AppendAllText(path, "\n");
            }
            else if(string.CompareOrdinal(damage, "unreadable key") == 0 && path.EndsWith(".key.json", StringComparison.Ordinal))
            {
                File.WriteAllText(path, "not json");
            }
        }
    }

    public void Dispose()
    {
        _fixture.Dispose();
    }

    /// <summary>
    /// What the build's target lists besides the sources and the references: the files the compiler is given for the
    /// consumer, and a property.
    /// </summary>
    private List<string> ManifestOf(BuildCall call)
    {
        var lines = new List<string> { "prop|Nullable=" + _nullable };

        if(_hasRuleSet)
            lines.Add("nokey|ruleset");

        if(string.CompareOrdinal(call.Project, "Consumer") == 0)
        {
            lines.Add("editorconfig|" + _fixture.FullPath("Consumer/.editorconfig"));
            lines.Add("additional|" + _fixture.FullPath("Consumer/rules.txt"));
            lines.Add("source|" + _fixture.FullPath("Consumer/obj/Generated.cs"));
        }

        return lines;
    }

    private static FakeProject Project(string name, string framework, string source, params string[] references)
    {
        return new FakeProject(name + "/" + name + ".csproj", new FakeUnit(framework, new string[] { source }, TreeFiles.ProjectReferences(references))
        {
            IntermediateAssembly = name + "/obj/Debug/" + framework + "/" + name + ".dll"
        });
    }

    private bool AsksForLog(BuildCall call)
    {
        return !LogElsewhere.Contains(call.Project);
    }

    private bool ClosesManifest(BuildCall call)
    {
        return !CutShort.Contains(call.Project);
    }

    private BuildAnswer Answer(BuildCall call)
    {
        var output = _fixture.FullPath(call.Project + "/obj/Debug/" + call.Framework + "/" + call.Project + ".dll");

        Calls.Add(new KeptBuildCall(call.Project, File.Exists(output)));

        if(Skipped.Contains(call.Project))
            return new BuildAnswer(0, null);

        Directory.CreateDirectory(Path.GetDirectoryName(output));
        File.WriteAllText(output, _assemblies[call.Project]);

        return Answers.GetValueOrDefault(call.Project);
    }
}