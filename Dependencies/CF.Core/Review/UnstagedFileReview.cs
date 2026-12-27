using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Texts;

namespace CF.Core.Review;

/// <summary>
/// Reviews what the working folder changed and is not staged, file by file: only the changed files git names are read,
/// each once, and judged from that text as the file at its place in the working folder, its findings kept to the lines
/// git's patch changed, or to the whole of a new file. No other source of the working folder is read, no folder is
/// analyzed and nothing of git's trees is read or written.
/// </summary>
/// <remarks>
/// <para>The steps: the settings that are there are read, for the folders they leave out; the changes are discovered; the
/// working policy is settled (the program version the settings ask for, the settings, strictly when the change touches
/// them); each changed source is checked to lie inside the repository and behind no link, then read once; the changes are
/// discovered again, and only a file whose change both discoveries saw alike, against the same index, is judged. The files
/// a confirmed discovery found added are recorded on the run.</para>
/// <para>A changed file in a folder the settings leave out is dropped from both discoveries and only counted in a note, as
/// the first one found it: it is never read, judged, given coverage, recorded as added or compared, and git is told no
/// language reads it. A new file there is not even looked at on disk, so a generator may remove it meanwhile. An unresolved
/// conflict or a change of the index stops the review wherever it is.</para>
/// <para>Nothing is atomic: the files are observed. A file that changed between the two discoveries, or whose text cannot
/// carry git's line numbers, is not judged and makes the review incomplete; the other files are judged as usual, so a
/// blocking finding in one still blocks. A change and a change back between the two discoveries is not seen.</para>
/// <para>Git's line numbers are those of the text git compares, after its filters. A filter that changes line breaks from
/// CRLF to LF keeps them; a filter of the repository's own that adds or removes lines is caught only when git names a line
/// past the end of the text read.</para>
/// </remarks>
public sealed class UnstagedFileReview
{
    private static string ChangedWhileRead { get; } = "not judged: it changed while the review read it; review again";

    private static string IndexChangedWhileRead { get; } = "the index changed while the review read the changed files; review again";

    private static string OutsideRepository { get; } = "not judged: its path does not lead to a file inside the repository";

    private static string OtherLineBreaks { get; } = "not judged: it breaks lines with characters other than LF and CRLF, so the lines git names cannot be matched to the text read";

    private readonly IUnstagedChanges _changes;
    private readonly IReadOnlyList<ILanguage> _languages;
    private readonly SettingsInTree _settings;
    private readonly FileReviewer _fileReviewer;
    private readonly IFileSystem _fileSystem;

    /// <summary>
    /// Creates the review.
    /// </summary>
    /// <param name="changes">Discovers the unstaged changes of a repository; it is asked twice in each review.</param>
    /// <param name="parts">The languages, the settings reader, the file reviewer and the file system, as a review of staged
    /// changes has them. The file system reads each changed file once and says which lie behind a link; git is not used.</param>
    /// <exception cref="ArgumentNullException">The discovery or the parts are null.</exception>
    /// <exception cref="ArgumentException">The parts lack the languages, the settings reader, the file reviewer or the file system.</exception>
    public UnstagedFileReview(IUnstagedChanges changes, ChangeSetReviewParts parts)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(parts);

        if(parts.Languages == null || parts.Settings == null || parts.FileReviewer == null || parts.FileSystem == null)
            throw new ArgumentException("A review of unstaged changes needs the languages, the settings reader, the file reviewer and the file system.", nameof(parts));

        _changes = changes;
        _languages = parts.Languages;
        _settings = parts.Settings;
        _fileReviewer = parts.FileReviewer;
        _fileSystem = parts.FileSystem;
    }

    /// <summary>
    /// Reviews the unstaged changes of the repository into the run. A discovery that fails, or an index that changes while
    /// the files are read, makes the review incomplete before anything is judged; the scope of the run is kept.
    /// </summary>
    /// <param name="request">The repository and the settings file to use.</param>
    /// <param name="run">A new run of an unstaged review, not quick and not of a whole folder; the projects of the files are
    /// read from the working folder.</param>
    /// <exception cref="ArgumentException">The run is not a run of an unstaged review.</exception>
    /// <exception cref="Rules.Settings.SettingsException">The settings file is missing when needed, or it or a shared file is wrong.</exception>
    internal void Review(UnstagedReviewRequest request, ReviewRun run)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(run);

        if(!IsUnstagedRun(run))
            throw new ArgumentException("The run must be a review of unstaged changes, neither quick nor of a whole folder.", nameof(run));

        var repository = request.Repository;
        var policies = new UnstagedPolicies(_languages, _settings, repository.WorkFolder, request.SettingsPath);

        // the folders left out must be known before git is asked; settings that are wrong are reported by Load, when needed
        policies.ReadSettings();

        var found = TryDiscover(repository, policies, run);

        if(found == null)
            return;

        AddNotes(found, run);

        var discovered = policies.WithoutExcluded(found);
        var files = UnstagedPolicies.FilesToReview(discovered, run);

        // before the second discovery, which may skip files that are new since
        policies.NoteExcluded(run);

        if(policies.RefusesOlderProgram(run))
            return;

        if(files.Count == 0 && !policies.ChangesTheSettings(discovered))
            return;

        // a settings file that is there is always read strictly, also when it is the only thing the change touches
        var settings = policies.Load(files, run);

        if(files.Count == 0)
            return;

        var judged = new List<FileToReview>();

        try
        {
            var captures = Capture(repository.WorkFolder, files);
            var again = TryDiscover(repository, policies, run);

            if(again == null)
                return;

            judged = Confirm(discovered, policies.WithoutExcluded(again), captures, run);
            JudgeEach(judged, settings, run, repository.WorkFolder);
        }
        finally
        {
            policies.Apply(settings, judged, run);
        }
    }

    private static bool IsUnstagedRun(ReviewRun run)
    {
        if(!run.Scope.HasValue || run.Scope.Value != ScopeKind.Unstaged)
            return false;

        return !run.Quick && !run.ReviewsFolder;
    }

    /// <summary>
    /// One discovery of the changes; nothing when it failed, which the run then records as the reason the review is
    /// incomplete. Git that cannot be run is a failed discovery too.
    /// </summary>
    private UnstagedChangeList TryDiscover(RepositoryLocation repository, UnstagedPolicies policies, ReviewRun run)
    {
        var changes = (UnstagedChangeList)null;

        try
        {
            changes = _changes.Read(repository, policies.LanguageIdOf, policies.SkipExcluded);
        }
        catch(GitException exception)
        {
            run.AddCoverage(Coverage.ForReviewScope("the unstaged changes could not be read: " + exception.Message));
            return null;
        }
        catch(TimeoutException exception)
        {
            run.AddCoverage(Coverage.ForReviewScope("the unstaged changes could not be read: " + exception.Message));
            return null;
        }

        if(changes.Succeeded)
            return changes;

        run.AddCoverage(Coverage.ForReviewScope(changes.Failure));

        return null;
    }

    private static void AddNotes(UnstagedChangeList changes, ReviewRun run)
    {
        foreach(var note in changes.Notes)
        {
            run.AddNote(note);
        }
    }

    /// <summary>
    /// Each changed source read once, from inside the repository and through no link; a file that cannot be is kept with
    /// the reason. Whether a link appeared on the way while the file was read is looked at again after the reading.
    /// </summary>
    private List<WorkingCapture> Capture(string workFolder, IReadOnlyList<ChangedFile> files)
    {
        var captures = new List<WorkingCapture>(files.Count);
        var inside = new List<WorkingCapture>(files.Count);

        foreach(var file in files)
        {
            var capture = new WorkingCapture(file, FullPathOf(workFolder, file.Path));

            captures.Add(capture);

            if(!IsInsideRepository(workFolder, file.Path))
            {
                capture.Failure = OutsideRepository;
                continue;
            }

            inside.Add(capture);
        }

        var throughNoLink = KeepThroughNoLink(workFolder, inside, false);

        foreach(var capture in throughNoLink)
        {
            ReadOnce(capture);
        }

        KeepThroughNoLink(workFolder, ReadCaptures(throughNoLink), true);

        return captures;
    }

    /// <summary>
    /// The captures whose path passes through no link. Before reading, a path through a link gets the reason it is not
    /// judged: a link inside leads to another file, which may be unchanged, so it is never followed. After reading, a link
    /// on the way means the path changed while it was read.
    /// </summary>
    private List<WorkingCapture> KeepThroughNoLink(string workFolder, List<WorkingCapture> captures, bool afterReading)
    {
        var kept = new List<WorkingCapture>(captures.Count);

        if(captures.Count == 0)
            return kept;

        var paths = new List<string>(captures.Count);

        foreach(var capture in captures)
        {
            paths.Add(capture.FullPath);
        }

        var answers = _fileSystem.FollowLinks(workFolder, paths);

        for(var i = 0; i < captures.Count; i++)
        {
            var capture = captures[i];
            var answer = answers[i];

            if(answer.Kind == LinkKind.None)
            {
                kept.Add(capture);
                continue;
            }

            if(afterReading)
            {
                capture.ChangedWhileRead = true;
                continue;
            }

            capture.Failure = NotFollowedReason(answer);
        }

        return kept;
    }

    private static string NotFollowedReason(LinkedPath answer)
    {
        if(answer.Kind == LinkKind.Inside)
            return "not judged: it lies behind the link " + answer.Link + ", and a review of unstaged changes does not follow a link to another file";

        return LinkedFiles.NotJudgedReason(answer, string.Empty);
    }

    private void ReadOnce(WorkingCapture capture)
    {
        try
        {
            capture.Text = _fileSystem.ReadAllText(capture.FullPath);
        }
        catch(IOException exception)
        {
            capture.Failure = "cannot be read: " + exception.Message;
        }
        catch(UnauthorizedAccessException exception)
        {
            capture.Failure = "cannot be read: " + exception.Message;
        }
    }

    private static List<WorkingCapture> ReadCaptures(List<WorkingCapture> captures)
    {
        var read = new List<WorkingCapture>(captures.Count);

        foreach(var capture in captures)
        {
            if(capture.Text != null)
                read.Add(capture);
        }

        return read;
    }

    /// <summary>
    /// The captures to judge: a file is judged only when both discoveries, the one before the files were read and the one
    /// after, against the same index, saw its change alike and its text was read whole. The files of the second discovery
    /// that agree with the first are the confirmed discovery; its added files are recorded on the run.
    /// </summary>
    private static List<FileToReview> Confirm(UnstagedChangeList discovered, UnstagedChangeList again, List<WorkingCapture> captures, ReviewRun run)
    {
        var judged = new List<FileToReview>();

        if(string.CompareOrdinal(discovered.IndexIdentity, again.IndexIdentity) != 0)
        {
            run.AddCoverage(Coverage.ForReviewScope(IndexChangedWhileRead));
            return judged;
        }

        var differing = new HashSet<string>(discovered.PathsThatDifferFrom(again), StringComparer.Ordinal);

        // Include paths first seen during confirmation. They have no capture to carry a failure below.
        foreach(var path in differing)
        {
            run.AddCoverage(path, CoverageStatus.Failed, ChangedWhileRead);
        }

        run.RecordAddedFiles(ConfirmedPart(again, differing));

        foreach(var capture in captures)
        {
            var reason = WhyNotJudged(capture, differing);

            if(reason != null)
            {
                run.AddCoverage(capture.Change.Path, CoverageStatus.Failed, reason);
                continue;
            }

            judged.Add(FileToReview.CapturedFromWorkingFolder(capture.Change.Path, capture.FullPath, capture.Change, capture.Text));
        }

        return judged;
    }

    private static UnstagedChangeList ConfirmedPart(UnstagedChangeList again, HashSet<string> differing)
    {
        var confirmed = new List<ChangedFile>(again.Files.Count);

        foreach(var file in again.Files)
        {
            if(!differing.Contains(file.Path))
                confirmed.Add(file);
        }

        return UnstagedChangeList.Found(again.IndexIdentity, confirmed, new Dictionary<string, string>(StringComparer.Ordinal), Array.Empty<string>());
    }

    private static string WhyNotJudged(WorkingCapture capture, HashSet<string> differing)
    {
        if(capture.ChangedWhileRead || differing.Contains(capture.Change.Path))
            return ChangedWhileRead;

        if(capture.Failure != null)
            return capture.Failure;

        return WhyLinesDoNotFit(capture.Text, capture.Change);
    }

    /// <summary>
    /// Why git's changed lines of a tracked file cannot be laid on the text read: a line break the analysis counts and git
    /// does not, or a line git names past the end of the text. Nothing for a new file, whose change is the whole file.
    /// </summary>
    private static string WhyLinesDoNotFit(string text, ChangedFile change)
    {
        if(change.Status != ChangeStatus.Modified)
            return null;

        if(HasOtherLineBreaks(text))
            return OtherLineBreaks;

        var count = GitLineCount(text);

        foreach(var range in change.ChangedLines)
        {
            var last = range.IsRemovalPoint ? range.StartLine : range.EndLine;

            if(last > count)
                return $"not judged: git names its line {last}, past the {count} lines read; a filter of the repository may change the text git compares";
        }

        return null;
    }

    /// <summary>
    /// Whether the text breaks a line with a character git does not count as a line break: a carriage return alone, or a
    /// next-line, line or paragraph separator, which the analysis counts.
    /// </summary>
    private static bool HasOtherLineBreaks(string text)
    {
        var characters = text.AsSpan();

        for(var i = 0; i < characters.Length; i++)
        {
            var character = characters[i];

            if(character == '\r' && (i + 1 == characters.Length || characters[i + 1] != '\n'))
                return true;

            if(character == '\u0085' || character == '\u2028' || character == '\u2029')
                return true;
        }

        return false;
    }

    /// <summary>
    /// The lines of the text as git counts them: one for each line feed, and one for a last line without one.
    /// </summary>
    private static int GitLineCount(string text)
    {
        var characters = text.AsSpan();
        var count = TextPieces.CountOf(characters, "\n".AsSpan());

        if(characters.Length > 0 && characters[characters.Length - 1] != '\n')
            count++;

        return count;
    }

    /// <summary>
    /// Judges each confirmed capture as the file at its place in the working folder, its project read from the working
    /// folder. A file whose judging fails is recorded as not reviewed and the others are judged.
    /// </summary>
    private void JudgeEach(List<FileToReview> judged, RuleSettings settings, ReviewRun run, string workFolder)
    {
        if(judged.Count == 0)
            return;

        // only a project or solution file is judged with no settings: it is read only when a rule is about it, and none is
        var rules = settings == null ? Array.Empty<RuleDefinition>() : settings.ActiveRules;

        run.ProjectStore = null;

        foreach(var file in judged)
        {
            try
            {
                _fileReviewer.ReviewCapturedWorkingFile(file, rules, run, workFolder);
            }
            catch(Exception exception) when(!ReviewBoundary.PassesThrough(exception))
            {
                run.AddCoverage(file.ReportedPath, CoverageStatus.Failed, DescribeFailure(exception));
            }
        }
    }

    private static string DescribeFailure(Exception exception)
    {
        if(ReviewBoundary.IsExpected(exception))
            return FailureText.Describe(exception);

        return "an error nobody expected stopped the review of this file: " + ReviewBoundary.MessageOf(exception);
    }

    private static string FullPathOf(string workFolder, string path)
    {
        return Path.Combine(workFolder, path.Replace('/', Path.DirectorySeparatorChar));
    }

    /// <summary>
    /// Whether a path git gave names a file below the top of the repository: relative, with no empty, current or parent
    /// part, and inside the work folder once made full.
    /// </summary>
    private static bool IsInsideRepository(string workFolder, string path)
    {
        // a backslash separates folders on Windows, where git never names a file with one
        if(Path.IsPathRooted(path) || (OperatingSystem.IsWindows() && path.Contains('\\')))
            return false;

        foreach(var part in TextPieces.PiecesOf(path.AsSpan(), '/'))
        {
            if(part.Length == 0 || string.CompareOrdinal(part, ".") == 0 || string.CompareOrdinal(part, "..") == 0)
                return false;
        }

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(workFolder)) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(FullPathOf(workFolder, path));

        // the file system of this machine tells paths apart without regard to case on Windows
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        return full.AsSpan().StartsWith(root.AsSpan(), comparison);
    }

    /// <summary>
    /// One changed source on its way to be judged: where it lies, the text read from it, or why it cannot be judged.
    /// </summary>
    private sealed class WorkingCapture
    {
        public WorkingCapture(ChangedFile change, string fullPath)
        {
            Change = change;
            FullPath = fullPath;
        }

        public ChangedFile Change { get; }

        public string FullPath { get; }

        public string Text { get; set; }

        public string Failure { get; set; }

        public bool ChangedWhileRead { get; set; }
    }
}