using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using CF.Adapters.Git;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.App.Review;
using CF.App.Tests.Support;
using CF.Composition;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CF.Languages.CSharp;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The desktop and the command line on the same unstaged changes. The desktop's Review screen runs Unstaged changes through the
/// review service composed as the program composes it, with the real git discovery; the command line is the program itself, started
/// as a process from a folder below the top. Both read the same disposable repository, and they must agree on the files, rules,
/// lines and severities they report, on what they covered and on the verdict.
/// </summary>
public sealed class UnstagedParityTests
{
    private static string DocumentedRule { get; } = /*lang=json,strict*/ """{"id":"PAR-DOC","language":"csharp","for":"method","severity":"block","title":"A method has documentation","require":{"documentationPresent":true}}""";

    private static string NoRunRule { get; } = /*lang=json,strict*/ """{"id":"PAR-RUN","language":"csharp","for":"method","severity":"warn","title":"No method named Run","where":{"name":"Run"},"forbid":true}""";

    private static string ProjectFile { get; } = "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <EnableNETAnalyzers>false</EnableNETAnalyzers>\n  </PropertyGroup>\n</Project>\n";

    private static string OrderPath { get; } = "src/Order.cs";

    private static string SiblingPath { get; } = "src/Sibling.cs";

    private static string StagedPath { get; } = "src/Staged.cs";

    private static string NewPath { get; } = "src/Feature/Fresh.cs";

    private static string IgnoredPath { get; } = "bin/Ignored.cs";

    private static string MethodA { get; } = "public int A(int x)\n{\n    return x;\n}\n";

    private static string MethodB { get; } = "public int B(int x)\n{\n    return x + 1;\n}\n";

    private static string MethodC { get; } = "public int C(int x)\n{\n    return x + 2;\n}\n";

    private static string MethodD { get; } = "public int D(int x)\n{\n    return x + 3;\n}\n";

    private static string DocumentedE { get; } = "/// <summary>Gives the number back.</summary>\npublic int E(int x)\n{\n    return x;\n}\n";

    private static string DocumentedRun { get; } = "/// <summary>Runs the order.</summary>\npublic int Run(int x)\n{\n    return x;\n}\n";

    private static string OrderCommitted { get; } = Class("Order", MethodA);

    private static string OrderStaged { get; } = Class("Order", MethodA, MethodB);

    private static string OrderWorking { get; } = Class("Order", MethodA, MethodB, MethodC);

    private static string StagedCommitted { get; } = Class("Staged", DocumentedE);

    private static string StagedOnly { get; } = Class("Staged", DocumentedE, MethodD);

    private static string Fresh { get; } = Class("Fresh", DocumentedRun, MethodD);

    private static string BlockLevel { get; } = "error";

    private static string WarnLevel { get; } = "warning";

    /// <summary>
    /// Method A breaks the documentation rule and is committed, method B was staged, and only method C was edited afterwards; an
    /// unchanged sibling only had its time touched, another file is staged and unchanged since, an ignored file breaks the rule, and a
    /// new file git does not track breaks it once and warns once. The command line, started below the top with a SARIF report written
    /// outside the repository, and the desktop's Run of Unstaged changes report the same three findings: C, and the new file's two.
    /// Both cover the same two files, the new one as new, give no reason for an incomplete review, and block. Neither changes the index
    /// or keeps a history.
    /// </summary>
    [AvaloniaFact]
    public async Task TheDesktopAndTheCommandLineReportTheSameNarrowedFindings()
    {
        using(var fixture = new ParityRepository())
        {
            fixture.CommitBaseline(OrderCommitted, StagedCommitted);
            fixture.Write(OrderPath, OrderStaged);
            fixture.Git("add", OrderPath);
            fixture.Write(OrderPath, OrderWorking);
            fixture.Write(StagedPath, StagedOnly);
            fixture.Git("add", StagedPath);
            fixture.TouchOnly(SiblingPath);
            fixture.Write(NewPath, Fresh);
            fixture.Write(IgnoredPath, Class("Ignored", MethodC));
            var indexBefore = fixture.IndexHash();
            var expected = Sorted(
                Location(OrderPath, LineOf(OrderWorking, "public int C"), "PAR-DOC", BlockLevel),
                Location(NewPath, LineOf(Fresh, "public int D"), "PAR-DOC", BlockLevel),
                Location(NewPath, LineOf(Fresh, "public int Run"), "PAR-RUN", WarnLevel));

            var command = fixture.RunCommandLine("src");
            var model = await ReviewOnDesktopAsync(fixture);

            Assert.True(command.ExitCode == 1, command.Describe());
            Assert.Equal(expected, CommandLineFindings(command.Run));
            Assert.Equal(expected, DesktopFindings(model));
            AssertTextNamesEveryFinding(command, expected);

            Assert.Equal("blocked", command.Property("commitfence/outcome").GetString());
            Assert.Equal("unstaged", command.Property("commitfence/scope").GetString());
            Assert.Equal(1, command.Property("commitfence/exitCode").GetInt32());
            Assert.Equal(2, command.Property("commitfence/coverage").GetProperty("reviewed").GetInt32());
            Assert.Equal(0, command.Property("commitfence/coverage").GetProperty("entries").GetArrayLength());
            Assert.True(command.Invocation().GetProperty("executionSuccessful").GetBoolean());

            Assert.Equal(VerdictKind.UnstagedFindings, model.Verdict.Kind);
            Assert.Equal("2 blocking findings in the unstaged changes", model.Verdict.Heading);
            Assert.True(model.Verdict.ShowsBlockUnstagedGlyph);
            Assert.True(model.Verdict.Facts[0].IsUnstaged);
            Assert.False(model.Reasons.HasAny);
            Assert.Equal(new string[] { NewPath, OrderPath }, PanelPaths(model));
            Assert.Equal(command.Property("commitfence/coverage").GetProperty("reviewed").GetInt32(), ReviewedPanelFiles(model));
            Assert.True(PanelFile(model, NewPath).IsNew);
            Assert.False(PanelFile(model, OrderPath).IsNew);

            foreach(var left in new string[] { SiblingPath, StagedPath, IgnoredPath })
            {
                Assert.DoesNotContain(left, command.Output, StringComparison.Ordinal);
                Assert.DoesNotContain(left, PanelPaths(model));
            }

            Assert.Equal(indexBefore, fixture.IndexHash());
            Assert.Empty(fixture.HistoryFiles());
        }
    }

    /// <summary>
    /// An unresolved conflict on the changed file, beside a new file and an edit of an unchanged sibling that both break the rule,
    /// stops both surfaces before anything is judged. The command line ends incomplete with exit code 2 and the desktop shows "Review
    /// incomplete"; neither reports a finding or a covered file, and both name the same failed part with the conflicted path in its
    /// reason.
    /// </summary>
    [AvaloniaFact]
    public async Task AConflictIsIncompleteOnBothSurfacesForTheSameReason()
    {
        using(var fixture = new ParityRepository())
        {
            fixture.CommitBaseline(OrderCommitted, StagedCommitted);
            fixture.Git("checkout", "-q", "-b", "other");
            fixture.Write(OrderPath, Class("Order", MethodB));
            fixture.Git("commit", "-q", "-am", "other side");
            fixture.Git("checkout", "-q", "main");
            fixture.Write(OrderPath, Class("Order", MethodC));
            fixture.Git("commit", "-q", "-am", "this side");
            Assert.NotEqual(0, fixture.TryGit("merge", "-q", "other"));
            fixture.Write(NewPath, Fresh);
            fixture.Write(SiblingPath, Class("Sibling", MethodA, MethodD));

            var command = fixture.RunCommandLine("src");
            var model = await ReviewOnDesktopAsync(fixture);

            Assert.True(command.ExitCode == 2, command.Describe());
            Assert.Empty(CommandLineFindings(command.Run));
            Assert.Equal("incomplete", command.Property("commitfence/outcome").GetString());
            Assert.Equal("unstaged", command.Property("commitfence/scope").GetString());
            Assert.Equal(0, command.Property("commitfence/coverage").GetProperty("reviewed").GetInt32());
            Assert.False(command.Invocation().GetProperty("executionSuccessful").GetBoolean());

            Assert.Equal(VerdictKind.Incomplete, model.Verdict.Kind);
            Assert.Equal("Review incomplete", model.Verdict.Heading);
            Assert.Empty(model.FileGroups);
            Assert.Equal(0, ReviewedPanelFiles(model));
            Assert.Equal(FailedParts(command), ReasonsAbout(model));
            Assert.Contains(OrderPath, FailedReasons(command), StringComparison.Ordinal);
            Assert.Contains(OrderPath, ReasonsText(model), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Opens the Review screen on the repository with the review service the program composes, chooses Unstaged changes and runs it,
    /// as a person does.
    /// </summary>
    private static async Task<ReviewViewModel> ReviewOnDesktopAsync(ParityRepository fixture)
    {
        var shownRules = new List<string>();
        var model = new ReviewViewModel(new ReviewParts
        {
            Review = Compose(fixture),
            Clock = new SystemClock(),
            Folder = Samples.Folder(fixture.Folder),
            ShowRule = shownRules.Add,
            Errors = Samples.ErrorsOrNone(null)
        });

        Assert.True(model.Choices[3].IsUnstaged);
        model.SelectedChoice = model.Choices[3];
        await model.RunCommand.ExecuteAsync(null);

        Assert.True(model.HasResult, "the desktop shows no result: " + model.BannerText);

        return model;
    }

    /// <summary>
    /// The review service as the composition root builds it for both programs, with git and the language started in the fixture's
    /// environment and the data folder in the fixture.
    /// </summary>
    private static IReviewService Compose(ParityRepository fixture)
    {
        var runner = fixture.Runner;
        var fileSystem = new SystemFileSystem();
        var git = new GitCommandLine(runner);
        var dataFolder = new FixedDataFolder(fixture.DataFolder);
        var languages = new List<ILanguage> { new CSharpLanguage(runner, fileSystem) };

        return CompositionRoot.CreateReviewService(new ReviewServiceRequest
        {
            Parts = new CompositionParts
            {
                FileSystem = fileSystem,
                Clock = new SystemClock(),
                ProcessRunner = runner,
                DataFolder = dataFolder,
                Git = git,
                ProductInfo = new ProductInfoService()
            },
            Languages = languages,
            Analyses = new ICodeAnalysis[] { new CSharpCodeAnalysis() },
            SettingsFile = new SettingsFile(fileSystem, new SettingsReader(languages)),
            History = new FileReviewHistory(dataFolder),
            Status = git,
            UnstagedChanges = new UnstagedGitChanges(runner)
        });
    }

    /// <summary>
    /// Every finding of the SARIF run as "path(line): rule, level", in order.
    /// </summary>
    private static List<string> CommandLineFindings(JsonElement run)
    {
        var found = new List<string>();

        foreach(var result in run.GetProperty("results").EnumerateArray())
        {
            var place = result.GetProperty("locations")[0].GetProperty("physicalLocation");
            var path = place.GetProperty("artifactLocation").GetProperty("uri").GetString();
            var line = place.GetProperty("region").GetProperty("startLine").GetInt32();

            found.Add(Location(path, line, result.GetProperty("ruleId").GetString(), result.GetProperty("level").GetString()));
        }

        found.Sort(string.CompareOrdinal);

        return found;
    }

    /// <summary>
    /// Every finding the desktop lists, under its file, as "path(line): rule, level", in order.
    /// </summary>
    private static List<string> DesktopFindings(ReviewViewModel model)
    {
        var found = new List<string>();

        foreach(var group in model.FileGroups)
        {
            foreach(var finding in group.Findings)
            {
                Assert.True(finding.Line.HasValue, $"{group.Path}: {finding.RuleId} has no line");
                found.Add(Location(group.Path, finding.Line.Value, finding.RuleId, finding.IsBlock ? BlockLevel : WarnLevel));
            }
        }

        found.Sort(string.CompareOrdinal);

        return found;
    }

    /// <summary>
    /// The plain text the command line keeps on the console names every finding at its path and line.
    /// </summary>
    private static void AssertTextNamesEveryFinding(CommandLineRun command, List<string> expected)
    {
        foreach(var location in expected)
        {
            var text = location.AsSpan();
            var head = text.Slice(0, text.IndexOf(')'));

            Assert.Contains(string.Concat(head, ","), command.Output, StringComparison.Ordinal);
        }
    }

    private static List<string> PanelPaths(ReviewViewModel model)
    {
        var paths = new List<string>();

        foreach(var file in model.Panel.Files)
        {
            paths.Add(file.Path);
        }

        paths.Sort(string.CompareOrdinal);

        return paths;
    }

    private static int ReviewedPanelFiles(ReviewViewModel model)
    {
        var reviewed = 0;

        foreach(var file in model.Panel.Files)
        {
            if(!file.IsNotReviewed)
                reviewed++;
        }

        return reviewed;
    }

    private static PanelFileViewModel PanelFile(ReviewViewModel model, string path)
    {
        foreach(var file in model.Panel.Files)
        {
            if(string.CompareOrdinal(file.Path, path) == 0)
                return file;
        }

        throw new InvalidOperationException(path + " is not in the panel.");
    }

    private static List<string> ReasonsAbout(ReviewViewModel model)
    {
        var about = new List<string>();

        foreach(var reason in model.Reasons.All)
        {
            about.Add(reason.About);
        }

        about.Sort(string.CompareOrdinal);

        return about;
    }

    private static string ReasonsText(ReviewViewModel model)
    {
        var text = new StringBuilder();

        foreach(var reason in model.Reasons.All)
        {
            text.Append(reason.About).Append(": ").Append(reason.Failed).Append(": ").Append(reason.Message).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>
    /// What the SARIF report says it could not review, by what it is about, in order.
    /// </summary>
    private static List<string> FailedParts(CommandLineRun command)
    {
        var parts = new List<string>();

        foreach(var entry in command.Property("commitfence/coverage").GetProperty("entries").EnumerateArray())
        {
            parts.Add(entry.GetProperty("what").GetString());
        }

        parts.Sort(string.CompareOrdinal);

        return parts;
    }

    private static string FailedReasons(CommandLineRun command)
    {
        var text = new StringBuilder();

        foreach(var entry in command.Property("commitfence/coverage").GetProperty("entries").EnumerateArray())
        {
            text.Append(entry.GetProperty("what").GetString()).Append(": ").Append(entry.GetProperty("reason").GetString()).Append('\n');
        }

        return text.ToString();
    }

    private static string Location(string path, int line, string ruleId, string level)
    {
        return $"{path}({line}): {ruleId}, {level}";
    }

    private static List<string> Sorted(params string[] items)
    {
        var sorted = new List<string>(items);

        sorted.Sort(string.CompareOrdinal);

        return sorted;
    }

    /// <summary>
    /// The line, counted from 1, on which the text first holds the marker.
    /// </summary>
    private static int LineOf(string text, string marker)
    {
        var span = text.AsSpan();
        var at = span.IndexOf(marker.AsSpan(), StringComparison.Ordinal);

        Assert.True(at >= 0, marker + " is not in the text");

        return span.Slice(0, at).Count('\n') + 1;
    }

    /// <summary>
    /// A public class in the namespace Demo with the methods, each one indented as a member and a blank line between two.
    /// </summary>
    private static string Class(string name, params string[] methods)
    {
        var text = new StringBuilder();

        text.Append("namespace Demo;\n\npublic class ").Append(name).Append("\n{\n");
        for(var i = 0; i < methods.Length; i++)
        {
            if(i > 0)
                text.Append('\n');

            AppendIndented(text, methods[i]);
        }

        text.Append("}\n");

        return text.ToString();
    }

    private static void AppendIndented(StringBuilder text, string method)
    {
        var rest = method.AsSpan();

        while(rest.Length > 0)
        {
            var end = rest.IndexOf('\n');
            var line = end < 0 ? rest : rest.Slice(0, end);

            if(line.Length > 0)
                text.Append("    ").Append(line);

            text.Append('\n');
            rest = end < 0 ? ReadOnlySpan<char>.Empty : rest.Slice(end + 1);
        }
    }

    /// <summary>
    /// A disposable repository in a temporary folder of its own, with a git configuration, a home and a data folder of its own: git,
    /// the review and the program started here never read the machine's settings or write its data.
    /// </summary>
    private sealed class ParityRepository : IDisposable
    {
        private static readonly TimeSpan _timeLimit = TimeSpan.FromMinutes(5);

        private readonly ProcessRunner _runner = new ProcessRunner();
        private readonly Dictionary<string, string> _environment;
        private readonly string _root;

        public ParityRepository()
        {
            _root = Path.Combine(Path.GetTempPath(), "cf-parity-" + Guid.NewGuid().ToString("N"));
            Folder = Path.Combine(_root, "repository");
            DataFolder = Path.Combine(_root, "data");

            var home = Path.Combine(_root, "home");
            var gitConfig = Path.Combine(_root, "gitconfig");

            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(home);
            File.WriteAllText(gitConfig, "[user]\n\tname = Parity Check\n\temail = parity@example.invalid\n[init]\n\tdefaultBranch = main\n[core]\n\tautocrlf = false\n\tlongpaths = true\n");
            _environment = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["GIT_CONFIG_GLOBAL"] = gitConfig,
                ["GIT_CONFIG_NOSYSTEM"] = "1",
                ["HOME"] = home,
                ["USERPROFILE"] = home,
                ["XDG_CONFIG_HOME"] = Path.Combine(home, ".config"),
                ["COMMITFENCE_DATA_FOLDER"] = DataFolder,
                ["GIT_TERMINAL_PROMPT"] = "0",
                ["GIT_OPTIONAL_LOCKS"] = "0",
                ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",
                ["DOTNET_NOLOGO"] = "1",
                ["GIT_DIR"] = null,
                ["GIT_WORK_TREE"] = null,
                ["GIT_INDEX_FILE"] = null,
                ["GIT_PREFIX"] = null
            };
            Git("init", "-q");
        }

        public string Folder { get; }

        public string DataFolder { get; }

        /// <summary>
        /// A process runner for the product's adapters, which starts every process in this repository's environment.
        /// </summary>
        public IProcessRunner Runner
        {
            get { return new EnvironmentRunner(_runner, _environment); }
        }

        /// <summary>
        /// The project, its settings with the two rules, an ignore list for bin and obj, the order, an unchanged sibling that breaks
        /// the documentation rule, and the staged file, committed.
        /// </summary>
        public void CommitBaseline(string order, string staged)
        {
            Write("Demo.csproj", ProjectFile);
            Write(".gitignore", "bin/\nobj/\n");
            Write("commitfence.json", "{ \"rules\": [" + DocumentedRule + "," + NoRunRule + "] }\n");
            Write(OrderPath, order);
            Write(SiblingPath, Class("Sibling", MethodA));
            Write(StagedPath, staged);
            Git("add", "-A");
            Git("commit", "-q", "-m", "initial");
        }

        public void Write(string relativePath, string text)
        {
            var path = Path.Combine(Folder, relativePath);

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
        }

        /// <summary>
        /// Moves the file's time on without changing a byte of it.
        /// </summary>
        public void TouchOnly(string relativePath)
        {
            var path = Path.Combine(Folder, relativePath);

            File.SetLastWriteTimeUtc(path, File.GetLastWriteTimeUtc(path).AddMinutes(5));
        }

        public string Git(params string[] arguments)
        {
            var result = Start("git", Folder, arguments);

            Assert.True(result.ExitCode == 0, $"git {string.Join(' ', arguments)} ended with {result.ExitCode}: {result.Error}");

            return result.Output;
        }

        public int TryGit(params string[] arguments)
        {
            return Start("git", Folder, arguments).ExitCode;
        }

        /// <summary>
        /// Starts the command line built with these tests, from the folder below the top, to review the unstaged changes with a SARIF
        /// report written outside the repository; the plain text stays on the console.
        /// </summary>
        public CommandLineRun RunCommandLine(string subfolder)
        {
            var program = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "commitfence.exe" : "commitfence");
            var report = Path.Combine(_root, "reports", Guid.NewGuid().ToString("N") + ".sarif");

            Directory.CreateDirectory(Path.GetDirectoryName(report));

            var result = Start(program, Path.Combine(Folder, subfolder), new string[] { "review", "--unstaged", "--format", "sarif", "--output", report });

            Assert.True(File.Exists(report), "the command line wrote no report: " + result.Output + result.Error);

            return new CommandLineRun(result, File.ReadAllText(report));
        }

        public string IndexHash()
        {
            return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(Folder, ".git", "index"))));
        }

        public List<string> HistoryFiles()
        {
            var found = new List<string>();

            if(!Directory.Exists(DataFolder))
                return found;

            foreach(var path in Directory.EnumerateFiles(DataFolder, "history*", SearchOption.AllDirectories))
            {
                found.Add(path);
            }

            return found;
        }

        public void Dispose()
        {
            if(!Directory.Exists(_root))
                return;

            // git keeps its objects read-only, which a plain delete does not remove on Windows
            foreach(var entry in Directory.EnumerateFileSystemEntries(_root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(entry, FileAttributes.Normal);
            }

            Directory.Delete(_root, true);
        }

        private ProcessResult Start(string program, string folder, IReadOnlyList<string> arguments)
        {
            return _runner.Run(new ProcessRequest
            {
                FileName = program,
                Arguments = arguments,
                WorkingFolder = folder,
                Environment = _environment,
                TimeLimit = _timeLimit
            });
        }
    }

    /// <summary>
    /// Starts what the product asks for with the repository's environment on top of what the request sets.
    /// </summary>
    private sealed class EnvironmentRunner : IProcessRunner
    {
        private readonly IProcessRunner _inner;
        private readonly Dictionary<string, string> _environment;

        public EnvironmentRunner(IProcessRunner inner, Dictionary<string, string> environment)
        {
            _inner = inner;
            _environment = environment;
        }

        public ProcessResult Run(ProcessRequest request)
        {
            var environment = new Dictionary<string, string>(_environment, StringComparer.Ordinal);

            if(request.Environment != null)
            {
                foreach(var variable in request.Environment)
                {
                    environment[variable.Key] = variable.Value;
                }
            }

            return _inner.Run(new ProcessRequest
            {
                FileName = request.FileName,
                Arguments = request.Arguments,
                WorkingFolder = request.WorkingFolder,
                Environment = environment,
                StandardInput = request.StandardInput,
                TimeLimit = request.TimeLimit
            });
        }
    }

    /// <summary>
    /// What the command line ended with, what it kept on the console, and the one run of its SARIF report.
    /// </summary>
    private sealed class CommandLineRun
    {
        private readonly ProcessResult _result;

        public CommandLineRun(ProcessResult result, string sarif)
        {
            _result = result;

            using(var document = JsonDocument.Parse(sarif))
            {
                Run = document.RootElement.GetProperty("runs")[0].Clone();
            }
        }

        public int ExitCode
        {
            get { return _result.ExitCode; }
        }

        public string Output
        {
            get { return _result.Output; }
        }

        /// <summary>
        /// The one run of the SARIF report.
        /// </summary>
        public JsonElement Run { get; }

        public JsonElement Property(string name)
        {
            return Run.GetProperty("properties").GetProperty(name);
        }

        public JsonElement Invocation()
        {
            return Run.GetProperty("invocations")[0];
        }

        public string Describe()
        {
            return $"the command line ended with {_result.ExitCode}:{Environment.NewLine}{_result.Output}{_result.Error}";
        }
    }
}