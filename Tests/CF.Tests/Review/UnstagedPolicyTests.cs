using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules.Settings;
using CF.Core.Setup;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The working policy of a review of unstaged changes: settings found as a review of staged changes finds them, read
/// strictly when the change touches them, and the policies applied to findings from the text captured from the working
/// folder.
/// </summary>
public sealed class UnstagedPolicyTests
{
    private static string FileRuleId { get; } = "IDE0005";

    private static string CapturedSource { get; } = "class Core\n{\n    // commitfence:allow TEAM001: the method is kept for the test\n    void Run() { }\n}\n";

    private static ChangedFile Change(string path, string language, ChangeStatus status)
    {
        var lines = status == ChangeStatus.Added ? new LineRange[] { LineRange.ForWholeFile() } : new LineRange[] { LineRange.ForLines(4, 4) };

        if(status == ChangeStatus.Deleted)
            lines = Array.Empty<LineRange>();

        return new ChangedFile { Path = path, Language = language, Status = status, ChangedLines = lines };
    }

    private static UnstagedChangeList Discovery(params ChangedFile[] files)
    {
        return UnstagedChangeList.Found("index", files, new Dictionary<string, string>(StringComparer.Ordinal), Array.Empty<string>());
    }

    private static Finding FindingOn(string file, FindingSource source, string ruleId)
    {
        return new Finding
        {
            RuleId = ruleId,
            Source = source,
            Severity = Severity.Warn,
            FileSeverity = source == FindingSource.EditorConfig ? "warning" : null,
            Language = "csharp",
            File = file,
            Line = 4,
            Message = "a finding of the test"
        };
    }

    private static SettingsException LoadFailure(UnstagedPolicies policies, IReadOnlyList<ChangedFile> files, ReviewRun run)
    {
        try
        {
            policies.Load(files, run);
        }
        catch(SettingsException failure)
        {
            return failure;
        }

        return null;
    }

    /// <summary>
    /// A change to the settings file alone has no file to judge, yet the settings are read strictly: broken JSON fails.
    /// </summary>
    [Fact]
    public void ChangedSettingsAloneAreReadStrictlyAndMalformedJsonFails()
    {
        using(var folder = new TestFolder())
        {
            var setup = new PolicySetup(folder.Path);
            var run = new ReviewRun();

            setup.Write("commitfence.json", "{ \"rules\": [ ");

            var policies = setup.Policies(null);
            var changes = Discovery(Change("commitfence.json", null, ChangeStatus.Modified));
            var files = UnstagedPolicies.FilesToReview(changes, run);

            Assert.Empty(files);
            Assert.True(policies.ChangesTheSettings(changes));
            Assert.False(policies.NeedsSettings(files));
            Assert.NotNull(LoadFailure(policies, files, run));
        }
    }

    /// <summary>
    /// With no settings file, a file of code stops the review while a project file read only for its rules needs none.
    /// </summary>
    [Fact]
    public void MissingSettingsAreRequiredForCodeAndOptionalForFilesReadOnlyWithRules()
    {
        using(var folder = new TestFolder())
        {
            var setup = new PolicySetup(folder.Path);
            var policies = setup.Policies(null);
            var run = new ReviewRun();
            var code = new List<ChangedFile> { Change("src/Core.cs", "csharp", ChangeStatus.Modified) };
            var project = new List<ChangedFile> { Change("src/Core.csproj", "csharp", ChangeStatus.Modified) };

            Assert.False(policies.RefusesOlderProgram(run));
            Assert.NotNull(LoadFailure(policies, code, run));
            Assert.False(policies.NeedsSettings(project));
            Assert.Null(policies.Load(project, run));
        }
    }

    /// <summary>
    /// The repository's own settings extend a shared file, found with the work folder as the fallback, and the review notes it.
    /// </summary>
    [Fact]
    public void ImplicitSettingsFindSharedRulesWithTheWorkFolderFallback()
    {
        using(var folder = new TestFolder())
        {
            var setup = new PolicySetup(folder.Path);
            var run = new ReviewRun();

            setup.Write("commitfence.json", /*lang=json,strict*/ "{ \"extends\": [\"team/commitfence.json\"], \"rules\": [] }");
            setup.Write("team/commitfence.json", /*lang=json,strict*/ "{ \"rules\": [] }");

            var policies = setup.Policies(null);
            var settings = policies.Load(new List<ChangedFile> { Change("src/Core.cs", "csharp", ChangeStatus.Modified) }, run);
            var result = run.ToResult(TimeSpan.Zero);

            Assert.Equal(Path.Combine(setup.WorkFolder, "commitfence.json"), policies.SettingsPath);
            Assert.Equal(setup.WorkFolder, policies.SharedFallbackFolder);
            Assert.Single(settings.SharedFiles);
            Assert.Contains(result.SharedRuleNotes, PolicySetup.NamesSharedRules);
        }
    }

    /// <summary>
    /// A given settings file finds its shared files from its own folder alone, is not taken for a change of the repository's settings, and leaves the repository's root where git has it.
    /// </summary>
    [Fact]
    public void ExplicitSettingsKeepTheirOwnResolutionAndTheRepositoryRoot()
    {
        using(var folder = new TestFolder())
        {
            var setup = new PolicySetup(folder.Path);
            var given = Path.Combine(folder.Path, "elsewhere", "commitfence.json");
            var run = new ReviewRun();

            setup.Write("commitfence.json", "{ \"rules\": [ ");
            setup.Write("team/commitfence.json", /*lang=json,strict*/ "{ \"rules\": [] }");
            Directory.CreateDirectory(Path.GetDirectoryName(given));
            File.WriteAllText(given, /*lang=json,strict*/ "{ \"extends\": [\"team/commitfence.json\"], \"rules\": [] }");

            var policies = setup.Policies(given);
            var changes = Discovery(Change("commitfence.json", null, ChangeStatus.Modified));

            Assert.Equal(given, policies.SettingsPath);
            Assert.Equal(setup.WorkFolder, policies.WorkFolder);
            Assert.Null(policies.SharedFallbackFolder);
            Assert.False(policies.ChangesTheSettings(changes));
            Assert.NotNull(LoadFailure(policies, new List<ChangedFile> { Change("src/Core.cs", "csharp", ChangeStatus.Modified) }, run));
        }
    }

    /// <summary>
    /// The folders a given settings file leaves out are those of the repository, not of the folder the settings lie in: their
    /// files have no language and leave the discovery, and the files beside them keep theirs with their fingerprints.
    /// </summary>
    [Fact]
    public void ExcludedFoldersOfGivenSettingsAreAnchoredToTheRepository()
    {
        using(var folder = new TestFolder())
        {
            var setup = new PolicySetup(folder.Path);
            var given = Path.Combine(folder.Path, "elsewhere", "commitfence.json");
            var files = new ChangedFile[] { Change("src/Gen/G.cs", "csharp", ChangeStatus.Modified), Change("src/Core.cs", "csharp", ChangeStatus.Modified) };
            var fingerprints = new Dictionary<string, string>(StringComparer.Ordinal) { ["src/Gen/G.cs"] = "g", ["src/Core.cs"] = "core" };

            Directory.CreateDirectory(Path.GetDirectoryName(given));
            File.WriteAllText(given, /*lang=json,strict*/ "{ \"excludeFolders\": [\"src/Gen\"], \"rules\": [] }");

            var policies = setup.Policies(given);

            policies.ReadSettings();

            var kept = policies.WithoutExcluded(UnstagedChangeList.Found("index", files, fingerprints, Array.Empty<string>()));

            Assert.Null(policies.LanguageIdOf("src/Gen/G.cs"));
            Assert.Equal("csharp", policies.LanguageIdOf("src/Core.cs"));
            Assert.Equal("src/Core.cs", Assert.Single(kept.Files).Path);
            Assert.Equal("core", kept.FingerprintOf("src/Core.cs"));
            Assert.Equal("index", kept.IndexIdentity);
        }
    }

    /// <summary>
    /// Settings that require a newer program refuse the review, which is incomplete for the settings file.
    /// </summary>
    [Fact]
    public void ANewerRequiredProgramRefusesTheReview()
    {
        using(var folder = new TestFolder())
        {
            var setup = new PolicySetup(folder.Path);
            var run = new ReviewRun();

            setup.Write("commitfence.json", /*lang=json,strict*/ "{ \"requires\": \"9.0.0.0\", \"rules\": [] }");

            var refused = setup.Policies(null).RefusesOlderProgram(run);
            var result = run.ToResult(TimeSpan.Zero);

            Assert.True(refused);
            Assert.Contains(result.Coverage, PolicySetup.IsFailedSettings);
        }
    }

    /// <summary>
    /// Files of no known language are counted in one note; a deleted file is not judged.
    /// </summary>
    [Fact]
    public void FilesOfNoKnownLanguageAreNotedAndDeletionsAreNotJudged()
    {
        using(var folder = new TestFolder())
        {
            var setup = new PolicySetup(folder.Path);
            var run = new ReviewRun();
            var changes = Discovery(
                Change("src/Core.cs", "csharp", ChangeStatus.Modified),
                Change("src/Old.cs", "csharp", ChangeStatus.Deleted),
                Change("notes.txt", null, ChangeStatus.Modified),
                Change("readme.md", null, ChangeStatus.Added));

            var files = UnstagedPolicies.FilesToReview(changes, run);
            var result = run.ToResult(TimeSpan.Zero);

            Assert.Equal("src/Core.cs", Assert.Single(files).Path);
            Assert.Contains("2 changed files of no known language were not looked at.", result.Summary, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Findings from a file's rule get that rule's metadata, listed once from the repository's root even when the settings were given from elsewhere.
    /// </summary>
    [Fact]
    public void AnApplicableFileRuleFindingGetsItsMetadataFromTheRepositoryRootOnce()
    {
        using(var folder = new TestFolder())
        {
            var setup = new PolicySetup(folder.Path);
            var given = Path.Combine(folder.Path, "elsewhere", "commitfence.json");
            var run = new ReviewRun();

            Directory.CreateDirectory(Path.GetDirectoryName(given));
            File.WriteAllText(given, /*lang=json,strict*/ "{ \"rules\": [] }");

            var policies = setup.Policies(given);
            var settings = policies.Load(new List<ChangedFile> { Change("src/Core.cs", "csharp", ChangeStatus.Modified) }, run);

            run.AddFindings(new Finding[] { FindingOn("src/Core.cs", FindingSource.EditorConfig, FileRuleId), FindingOn("src/Other.cs", FindingSource.EditorConfig, FileRuleId) });
            policies.Apply(settings, Array.Empty<FileToReview>(), run);

            var result = run.ToResult(TimeSpan.Zero);

            Assert.Equal(1, setup.Rules.Reads);
            Assert.Equal(setup.WorkFolder, setup.Rules.Folder);
            Assert.Equal(FileRuleId, result.RuleOf(result.Findings[0]).File.Id);
        }
    }

    /// <summary>
    /// No finding from a file's rule, no listing of the repository's rules.
    /// </summary>
    [Fact]
    public void FindingsWithoutAFileRuleNeverListTheRepositoryRules()
    {
        using(var folder = new TestFolder())
        {
            var setup = new PolicySetup(folder.Path);
            var run = new ReviewRun();

            run.AddFindings(new Finding[] { FindingOn("src/Core.cs", FindingSource.CodeRule, "TEAM002") });
            setup.Policies(null).Apply(null, Array.Empty<FileToReview>(), run);

            var result = run.ToResult(TimeSpan.Zero);

            Assert.Equal(0, setup.Rules.Reads);
            Assert.Single(result.Findings);
        }
    }

    /// <summary>
    /// An allow comment counts from the captured text; a file the review did not capture is not read for one.
    /// </summary>
    [Fact]
    public void AllowCommentsComeFromTheCapturedTextAndNothingElseOfTheWorkingFolder()
    {
        using(var folder = new TestFolder())
        {
            var setup = new PolicySetup(folder.Path);
            var run = new ReviewRun();
            var change = Change("src/Core.cs", "csharp", ChangeStatus.Modified);
            var capture = FileToReview.CapturedFromWorkingFolder("src/Core.cs", Path.Combine(setup.WorkFolder, "src", "Core.cs"), change, CapturedSource);

            // the disk holds no Core.cs, and a sibling the review did not capture holds an allow comment of its own
            setup.Write("src/Sibling.cs", CapturedSource);
            run.AddFindings(new Finding[] { FindingOn("src/Core.cs", FindingSource.CodeRule, "TEAM001"), FindingOn("src/Sibling.cs", FindingSource.CodeRule, "TEAM001") });
            setup.Policies(null).Apply(null, new FileToReview[] { capture }, run);

            var result = run.ToResult(TimeSpan.Zero);

            Assert.Equal("src/Core.cs", Assert.Single(result.ExemptedFindings).Finding.File);
            Assert.Equal("src/Sibling.cs", Assert.Single(result.Findings).File);
        }
    }

    /// <summary>
    /// A repository folder of a test, with the real settings reader and a language whose repository rules are counted.
    /// </summary>
    private sealed class PolicySetup
    {
        private readonly IReadOnlyList<ILanguage> _languages;

        public PolicySetup(string testFolder)
        {
            WorkFolder = Path.Combine(testFolder, "repository");
            Directory.CreateDirectory(WorkFolder);
            Rules = new CountingRules();
            _languages = new ILanguage[] { new RuledLanguage(Rules) };
        }

        public string WorkFolder { get; }

        public CountingRules Rules { get; }

        public static bool NamesSharedRules(string note)
        {
            return note.StartsWith("Shared rules read from", StringComparison.Ordinal);
        }

        public static bool IsFailedSettings(Coverage entry)
        {
            return entry.Status == CoverageStatus.Failed && string.CompareOrdinal(entry.What, "commitfence.json") == 0;
        }

        public void Write(string path, string text)
        {
            var fullPath = Path.Combine(WorkFolder, path);

            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            File.WriteAllText(fullPath, text);
        }

        public UnstagedPolicies Policies(string givenSettingsPath)
        {
            var fileSystem = new SystemFileSystem();
            var settings = new SettingsInTree(fileSystem, new SettingsFile(fileSystem, new SettingsReader(_languages)), FixedProduct.ProgramVersion);

            return new UnstagedPolicies(_languages, settings, WorkFolder, givenSettingsPath);
        }
    }

    /// <summary>
    /// The rules of the repository's own files: one rule, and how often and from where they were listed.
    /// </summary>
    private sealed class CountingRules : IRepositoryRules
    {
        public int Reads { get; private set; }

        public string Folder { get; private set; }

        public FileRuleListing Read(string repositoryFolder)
        {
            Reads++;
            Folder = repositoryFolder;

            var rule = new FileRule { Id = FileRuleId, Title = "Remove unnecessary usings", File = ".editorconfig", Language = "csharp", Exceptions = Array.Empty<FileRulePlace>() };

            return new FileRuleListing("csharp", ".editorconfig", new FileRule[] { rule }, Array.Empty<string>());
        }
    }

    /// <summary>
    /// The test language with repository rules, which reads a project file only when a rule is about it.
    /// </summary>
    private sealed class RuledLanguage : ILanguage
    {
        private readonly TestLanguage _language = new TestLanguage();

        public RuledLanguage(IRepositoryRules rules)
        {
            RepositoryRules = rules;
        }

        public string Id
        {
            get { return _language.Id; }
        }

        public string Name
        {
            get { return _language.Name; }
        }

        public IArtifactCatalog Catalog
        {
            get { return _language.Catalog; }
        }

        public ICodeReader Reader
        {
            get { return _language.Reader; }
        }

        public IToolchain Toolchain
        {
            get { return null; }
        }

        public IRepositoryRules RepositoryRules { get; }

        public IReadOnlyList<string> FileEndings { get; } = new string[] { ".cs", ".csproj" };

        public string FullReviewNote
        {
            get { return _language.FullReviewNote; }
        }

        public IReadOnlyList<IDoctorCheck> DoctorChecks
        {
            get { return _language.DoctorChecks; }
        }

        public bool OwnsFile(string path)
        {
            return _language.OwnsFile(path) || path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
        }

        public bool CanHoldArtifact(string path, string artifactType)
        {
            return OwnsFile(path);
        }

        public bool ReadsOnlyWithApplicableRules(string path)
        {
            return path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
        }

        public IReadOnlyList<SourceExemption> ReadExemptions(CodeFile file)
        {
            return _language.ReadExemptions(file);
        }
    }
}