using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CF.App.Rules;
using CF.App.Rules.Page;
using CF.App.Shell;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.App.Tests.Support;

/// <summary>
/// The Rules screen over a repository folder in a temporary place: the real rule service reading and writing its settings file,
/// the rules of .editorconfig as the test sets them, and settings changes that happen when the test raises them.
/// </summary>
internal sealed class RulesHost : IDisposable
{
    private readonly TestFolder _folder = new TestFolder();

    public RulesHost(string settings = SettingsText.Four, IReadOnlyList<FileRule> fileRules = null, Action<RuleServiceDouble> prepare = null, ErrorReport errors = null)
    {
        RepositoryPath = Path.Combine(_folder.Path, "invoicing");
        Directory.CreateDirectory(RepositoryPath);
        SettingsPath = Path.Combine(RepositoryPath, "commitfence.json");
        if(settings != null)
            File.WriteAllText(SettingsPath, settings);

        Service = new RuleServiceDouble(Path.Combine(_folder.Path, "data"));
        SetFileRules(fileRules ?? new List<FileRule>());
        prepare?.Invoke(Service);
        var catalog = new RuleCatalog(Service.ListCatalogs(null, null));

        Model = new RulesViewModel(new RulesParts
        {
            Rules = Service,
            Folder = Samples.Folder(RepositoryPath),
            Catalog = catalog,
            SettingsChanges = Settings,
            EditorConfigChanges = EditorConfig,
            Errors = Samples.ErrorsOrNone(errors)
        });
        Loaded = Signals.FileRulesArrived(Model);
    }

    public string RepositoryPath { get; }

    public string SettingsPath { get; }

    public RuleServiceDouble Service { get; }

    public ManualChanges Settings { get; } = new ManualChanges();

    public ManualChanges EditorConfig { get; } = new ManualChanges();

    public RulesViewModel Model { get; }

    /// <summary>
    /// Completes when the rules of .editorconfig have first been listed.
    /// </summary>
    public Task Loaded { get; }

    /// <summary>
    /// Rules of .editorconfig as the listing of the rule service answers them, for the next time they are asked for.
    /// </summary>
    public void SetFileRules(IReadOnlyList<FileRule> rules)
    {
        Service.FileListings = rules.Count == 0 ? new List<FileRuleListing>() : new List<FileRuleListing> { new FileRuleListing("csharp", ".editorconfig", rules, new List<string>()) };
    }

    public byte[] SettingsBytes()
    {
        return File.ReadAllBytes(SettingsPath);
    }

    public IReadOnlyList<RuleDefinition> StoredRules()
    {
        return Service.ListRules(SettingsPath);
    }

    /// <summary>
    /// The ids of the rows the list draws, team rules and rules of .editorconfig, in the order of the list.
    /// </summary>
    public IReadOnlyList<string> RowIds()
    {
        return Model.Items.Select(item => item switch
        {
            TeamRuleRowViewModel team => team.Id,
            FileRuleRowViewModel file => file.Id,
            _ => string.Empty
        }).Where(id => id.Length > 0).ToList();
    }

    public TeamRuleRowViewModel Row(string id)
    {
        return Model.Items.OfType<TeamRuleRowViewModel>().First(row => row.Id == id);
    }

    /// <summary>
    /// Opens the page of a team rule, as choosing its row does.
    /// </summary>
    public RulePageViewModel Open(string id)
    {
        Model.SelectedItem = Row(id);
        return Model.CurrentPage ?? throw new InvalidOperationException("no page is open for " + id);
    }

    public static FileRule ScopedRule()
    {
        const string id = "IDE0055";
        var main = new FileRulePlace("*.cs", 14)
        {
            Setting = "error",
            State = FileRuleState.On,
            Severity = Severity.Block,
            Lines = new FileLine[] { new FileLine(1, "[*.cs]"), new FileLine(14, $"dotnet_diagnostic.{id}.severity = error") },
            Matches = MatchesEveryPath
        };
        var tests = new FileRulePlace("tests/**/*.cs", 18)
        {
            Setting = "suggestion",
            State = FileRuleState.On,
            Severity = Severity.Warn,
            Lines = new FileLine[] { new FileLine(16, "[tests/**/*.cs]"), new FileLine(17, "# Formatting in tests"), new FileLine(18, $"dotnet_diagnostic.{id}.severity = suggestion") },
            Matches = IsTestPath
        };
        var generated = new FileRulePlace("**/Generated/*.cs", 21)
        {
            Setting = "none",
            State = FileRuleState.Off,
            Lines = new FileLine[] { new FileLine(20, "[**/Generated/*.cs]"), new FileLine(21, $"dotnet_diagnostic.{id}.severity = none") },
            Matches = IsGeneratedPath
        };
        var designer = new FileRulePlace("*.Designer.cs", 24)
        {
            Setting = "none",
            State = FileRuleState.Off,
            Lines = new FileLine[] { new FileLine(23, "[*.Designer.cs]"), new FileLine(24, $"dotnet_diagnostic.{id}.severity = none") },
            Matches = IsDesignerPath
        };

        return new FileRule
        {
            Id = id,
            Title = "Fix formatting",
            File = ".editorconfig",
            Language = "C#",
            Main = main,
            Exceptions = new FileRulePlace[] { tests, generated, designer }
        };
    }

    public static FileRule FileRule(FileRuleSample sample)
    {
        var lines = new List<FileLine> { new FileLine(sample.Line - 1, "[*.cs]"), new FileLine(sample.Line, $"dotnet_diagnostic.{sample.Id}.severity = {sample.Setting}"), new FileLine(sample.Line + 1, "# the next rule") };

        return Core.Code.FileRule.ForCSharp(new CSharpFileRuleRequest
        {
            Id = sample.Id,
            Title = sample.Title,
            Setting = sample.Setting,
            State = sample.State,
            Severity = sample.Severity,
            File = ".editorconfig",
            Line = sample.Line,
            Lines = lines
        });
    }

    public void Dispose()
    {
        Model.Dispose();
        _folder.Dispose();
    }

    public static FileRulePlace Place(string pattern, int line, string setting, Severity severity)
    {
        return new FileRulePlace(pattern, line)
        {
            Setting = setting,
            State = FileRuleState.On,
            Severity = severity,
            Lines = Array.Empty<FileLine>(),
            Matches = MatchesEveryPath
        };
    }

    private static bool MatchesEveryPath(string path)
    {
        return true;
    }

    private static bool IsTestPath(string path)
    {
        return path.StartsWith("tests/", StringComparison.Ordinal);
    }

    private static bool IsGeneratedPath(string path)
    {
        return path.Contains("/Generated/", StringComparison.Ordinal);
    }

    private static bool IsDesignerPath(string path)
    {
        return path.EndsWith(".Designer.cs", StringComparison.Ordinal);
    }
}