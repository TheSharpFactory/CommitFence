using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Rules;
using CF.Core.Rules.Settings;

namespace CF.Core.Review;

/// <summary>
/// The working policy of one review of unstaged changes, with the conventions of a review of staged changes: the lowest
/// program version the settings ask for, settings that are required only when a file needs them, a settings file that is
/// read strictly when the change touches it, the note on files of no known language, and the display metadata of a
/// file's rule looked up only when a finding needs it. Allow comments are read from the text the review captured from the
/// working folder, never from git or a second read of the disk.
/// </summary>
/// <remarks>
/// The steps in the order a review takes them: <see cref="ReadSettings" />, the discovery with <see cref="LanguageIdOf" />
/// and <see cref="SkipExcluded" />, <see cref="WithoutExcluded" />, <see cref="FilesToReview" />, <see cref="NoteExcluded" />,
/// <see cref="RefusesOlderProgram" />, then, when there are files to judge or <see cref="ChangesTheSettings" />,
/// <see cref="Load" />; after the files are judged, <see cref="Apply" />, also when judging them failed.
/// </remarks>
internal sealed class UnstagedPolicies
{
    private readonly IReadOnlyList<ILanguage> _languages;
    private readonly SettingsInTree _settings;
    private readonly HashSet<string> _leftOut = new HashSet<string>(StringComparer.Ordinal);
    private bool _settingsRead;
    private RuleSettings _present;
    private ExceptionDispatchInfo _settingsFailure;
    private FolderExclusions _exclusions;

    /// <summary>
    /// Creates the policy of a review of the repository's working folder.
    /// </summary>
    /// <param name="languages">The languages of the review.</param>
    /// <param name="settings">The reader of the settings file.</param>
    /// <param name="workFolder">The top folder of the repository: git's root, also when the review runs from a folder below it.</param>
    /// <param name="givenSettingsPath">The settings file the review was told to use, or null to use the repository's own.</param>
    public UnstagedPolicies(IReadOnlyList<ILanguage> languages, SettingsInTree settings, string workFolder, string givenSettingsPath)
    {
        ArgumentNullException.ThrowIfNull(languages);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(workFolder);

        _languages = languages;
        _settings = settings;
        WorkFolder = workFolder;
        GivenSettingsPath = givenSettingsPath;
        SettingsPath = givenSettingsPath == null ? Path.Combine(workFolder, TreeUnderReview.DefaultSettingsFile) : givenSettingsPath;
        SharedFallbackFolder = givenSettingsPath == null ? workFolder : null;
    }

    /// <summary>
    /// The top folder of the repository. A settings file given from elsewhere does not move it: the files' own rules and
    /// their paths stay the repository's.
    /// </summary>
    public string WorkFolder { get; }

    /// <summary>The settings file the review was told to use, or null when the repository's own is used.</summary>
    public string GivenSettingsPath { get; }

    /// <summary>The settings file of this review: the one given, or the file of the default name at the top of the repository.</summary>
    public string SettingsPath { get; }

    /// <summary>
    /// Where a shared file the repository's own settings extend is looked for when it is not found beside them: the work
    /// folder. Null for a settings file that was given, whose shared files are found from its own folder alone.
    /// </summary>
    public string SharedFallbackFolder { get; }

    /// <summary>
    /// Says to a discovery whether a path lies in a folder left out, and counts the file for <see cref="NoteExcluded" />; null
    /// when the settings leave no folder out.
    /// </summary>
    public Func<string, bool> SkipExcluded
    {
        get
        {
            if(_exclusions == null)
                return null;

            return LeavesOut;
        }
    }

    /// <summary>
    /// Reads the settings that are there, once, for the folders they leave out. Settings that are missing or wrong leave
    /// nothing out; what is wrong with them is kept for <see cref="Load" />, because a review that finds nothing to judge
    /// does not need them.
    /// </summary>
    public void ReadSettings()
    {
        if(_settingsRead)
            return;

        _settingsRead = true;

        try
        {
            _present = _settings.Load(SettingsPath, false, SharedFallbackFolder);
        }
        catch(SettingsException exception)
        {
            _settingsFailure = ExceptionDispatchInfo.Capture(exception);
            return;
        }

        if(_present != null && _present.ExcludeFolders.Count > 0)
            _exclusions = new FolderExclusions(WorkFolder, _present.ExcludeFolders);
    }

    /// <summary>
    /// The language a discovery treats a path as a source of. A path in a folder left out has none, so that git is not asked
    /// for its lines and a filter on it does not fail the discovery.
    /// </summary>
    /// <param name="path">The path git gives, relative to the top of the repository.</param>
    /// <returns>The identifier of the language, or null when none reads the path.</returns>
    public string LanguageIdOf(string path)
    {
        if(IsExcluded(path))
            return null;

        var language = ReviewLanguages.OwnerOf(_languages, path);

        return language == null ? null : language.Id;
    }

    /// <summary>
    /// The changes of a successful discovery outside the folders left out, compared by the path git gives alone. The files
    /// dropped here are counted for <see cref="NoteExcluded" /> with those the discovery skipped.
    /// </summary>
    /// <param name="changes">The changes a successful discovery found.</param>
    /// <returns>The same discovery without the files of the folders left out.</returns>
    public UnstagedChangeList WithoutExcluded(UnstagedChangeList changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        if(_exclusions == null)
            return changes;

        var kept = new List<ChangedFile>(changes.Files.Count);
        var fingerprints = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach(var file in changes.Files)
        {
            if(LeavesOut(file.Path))
                continue;

            kept.Add(file);
            fingerprints[file.Path] = changes.FingerprintOf(file.Path);
        }

        return UnstagedChangeList.Found(changes.IndexIdentity, kept, fingerprints, changes.Notes);
    }

    /// <summary>
    /// Notes how many changed files, of any language, the folder settings left out so far, in the words of a review of a whole
    /// folder: each file once, whether the discovery skipped it or listed it.
    /// </summary>
    /// <param name="run">The review, which receives the note; none when nothing was left out.</param>
    public void NoteExcluded(ReviewRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        if(_leftOut.Count > 0)
            run.AddNote(ChangeSetReview.DescribeExcluded(_leftOut.Count));
    }

    /// <summary>
    /// The changed files to judge: those of a known language that are still in the working folder. The files of no known
    /// language are counted in one note; a deleted file has no source to judge.
    /// </summary>
    /// <param name="changes">The changes a successful discovery found.</param>
    /// <param name="run">The review, which receives the note.</param>
    /// <returns>The files to judge, in the order of the discovery.</returns>
    public static IReadOnlyList<ChangedFile> FilesToReview(UnstagedChangeList changes, ReviewRun run)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(run);

        var files = new List<ChangedFile>();
        var unknown = 0;

        foreach(var file in changes.Files)
        {
            if(file.Language == null)
            {
                unknown++;
                continue;
            }

            if(file.Status != ChangeStatus.Deleted)
                files.Add(file);
        }

        if(unknown > 0)
            run.AddNote(NotLookedAtNote(unknown));

        return files;
    }

    /// <summary>
    /// Whether the review stops because the program is older than the settings, or a shared file they extend, ask for:
    /// then the review is incomplete and judges nothing. A shared file that cannot be found is named first, by a
    /// <see cref="SettingsException" />.
    /// </summary>
    /// <param name="run">The review, which receives the refusal.</param>
    /// <returns>True when the review was refused.</returns>
    public bool RefusesOlderProgram(ReviewRun run)
    {
        return _settings.RefusesOlderProgram(SettingsPath, run, SharedFallbackFolder);
    }

    /// <summary>
    /// Whether the change adds or edits the repository's own settings file: then that file is read strictly even when
    /// nothing else is to judge, because a broken file would refuse every later review. A settings file that was given
    /// is not the repository's and is not looked for among the changes.
    /// </summary>
    /// <param name="changes">The changes a successful discovery found.</param>
    /// <returns>True when the settings must be read.</returns>
    public bool ChangesTheSettings(UnstagedChangeList changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        if(GivenSettingsPath != null)
            return false;

        foreach(var file in changes.Files)
        {
            // The settings file may be opened through a case-insensitive file system.
            if(file.Status != ChangeStatus.Deleted && string.Equals(file.Path, TreeUnderReview.DefaultSettingsFile, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether the files need a settings file: a file that is read only when a rule is about it (a project or solution
    /// file) does not.
    /// </summary>
    /// <param name="files">The files to judge.</param>
    /// <returns>True when a missing settings file stops the review.</returns>
    public bool NeedsSettings(IReadOnlyList<ChangedFile> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        foreach(var file in files)
        {
            var language = ReviewLanguages.OwnerOf(_languages, file.Path);

            if(language == null || !language.ReadsOnlyWithApplicableRules(file.Path))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The settings of the review, with the shared files they extend, and the notes on those shared files. A settings
    /// file that exists is always read strictly; a missing one is an error only when <see cref="NeedsSettings" />. Settings
    /// that <see cref="ReadSettings" /> read are not read again.
    /// </summary>
    /// <param name="files">The files to judge; empty when only the settings changed.</param>
    /// <param name="run">The review, which receives the notes on shared rules.</param>
    /// <returns>The settings; null when there are none and none are needed.</returns>
    /// <exception cref="SettingsException">The settings file is missing when needed, or it or a shared file is wrong.</exception>
    public RuleSettings Load(IReadOnlyList<ChangedFile> files, ReviewRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        ReadSettings();

        if(_settingsFailure != null)
            _settingsFailure.Throw();

        var settings = _present;

        // settings that are missing are asked for once more only to say so
        if(settings == null && NeedsSettings(files))
            settings = _settings.Load(SettingsPath, true, SharedFallbackFolder);

        SettingsInTree.NoteSharedRules(settings, run);

        return settings;
    }

    /// <summary>
    /// Applies the policies to what the review found: allow comments from the captured text, the strictness of the
    /// settings, and the rule each finding came from. The rules of the repository's own files are listed only when a
    /// finding from such a file needs them, and at most once.
    /// </summary>
    /// <param name="settings">The settings of the review, or null when none were read.</param>
    /// <param name="captured">The files judged, each with the text captured from the working folder.</param>
    /// <param name="run">The review whose findings are settled.</param>
    public void Apply(RuleSettings settings, IReadOnlyList<FileToReview> captured, ReviewRun run)
    {
        ArgumentNullException.ThrowIfNull(captured);
        ArgumentNullException.ThrowIfNull(run);

        var policy = new WorkingCopyPolicy(_languages, WorkFolder, settings, captured);
        var strictness = settings == null ? Strictness.Standard : settings.Strictness;
        var rules = settings == null ? null : settings.ActiveRules;

        run.ApplyPolicies(strictness, policy.ReadExemptions, rules, policy.ReadFileRules);
    }

    private bool IsExcluded(string path)
    {
        return _exclusions != null && _exclusions.ExcludesFile(path);
    }

    private bool LeavesOut(string path)
    {
        if(!IsExcluded(path))
            return false;

        // git lists a nested repository as its folder, with a slash at the end, which is no file to count
        if(!path.EndsWith('/'))
            _leftOut.Add(path);

        return true;
    }

    private static string NotLookedAtNote(int count)
    {
        var files = count == 1 ? "changed file" : "changed files";
        var verb = count == 1 ? "was" : "were";

        return $"{count} {files} of no known language {verb} not looked at.";
    }

    /// <summary>
    /// What one review's policies read on demand: the allow comments of a captured file and the rules of the repository's
    /// own files.
    /// </summary>
    private sealed class WorkingCopyPolicy
    {
        private readonly IReadOnlyList<ILanguage> _languages;
        private readonly string _workFolder;
        private readonly RuleSettings _settings;
        private readonly IReadOnlyList<FileToReview> _captured;

        public WorkingCopyPolicy(IReadOnlyList<ILanguage> languages, string workFolder, RuleSettings settings, IReadOnlyList<FileToReview> captured)
        {
            _languages = languages;
            _workFolder = workFolder;
            _settings = settings;
            _captured = captured;
        }

        public IReadOnlyList<FileRule> ReadFileRules()
        {
            return ChangeSetPolicies.FileRulesOf(_languages, _workFolder, _settings);
        }

        /// <summary>
        /// The allow comments of the finding's file, from the text the review captured: a file the review did not capture
        /// has none here, because nothing else of the working folder may be read.
        /// </summary>
        public IReadOnlyList<SourceExemption> ReadExemptions(Finding finding)
        {
            var file = FindCapture(finding.File);

            if(file == null || file.TextFromWorkingFolder == null)
                return Array.Empty<SourceExemption>();

            var path = ReportedPathOf(file);
            var language = ReviewLanguages.OwnerOf(_languages, path);

            if(language == null)
                return Array.Empty<SourceExemption>();

            return ExemptionFilter.Read(language, new CodeFile(path, language.Id, file.TextFromWorkingFolder));
        }

        private FileToReview FindCapture(string path)
        {
            if(path == null)
                return null;

            foreach(var file in _captured)
            {
                if(string.CompareOrdinal(ReportedPathOf(file), path) == 0)
                    return file;
            }

            var changes = new List<ChangedFile>(_captured.Count);

            foreach(var file in _captured)
            {
                if(file.Change != null)
                    changes.Add(file.Change);
            }

            var change = ReachFilter.FindFile(path, changes);

            return change == null ? null : CaptureOf(change);
        }

        private FileToReview CaptureOf(ChangedFile change)
        {
            foreach(var file in _captured)
            {
                if(ReferenceEquals(file.Change, change))
                    return file;
            }

            return null;
        }

        private static string ReportedPathOf(FileToReview file)
        {
            return file.ReportedPath.Replace('\\', '/');
        }
    }
}