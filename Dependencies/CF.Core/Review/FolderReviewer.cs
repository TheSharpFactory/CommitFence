using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Structure;

namespace CF.Core.Review;

/// <summary>
/// Reviews the whole of a folder on command, with no build: the files of code of a language that has an analysis are judged
/// together by one call of that analysis over the folder, where they lie in the working folder; every other file goes through
/// the file reviewer as in any review without a build.
/// </summary>
/// <remarks>
/// Only the files git lists are reviewed. A file on disk that git does not list takes part in what the analysis reads, so
/// that names resolve, and gets no finding and no coverage. A listed file that the analysis of the folder does not read, such
/// as one under a folder named bin or obj, is judged on its own and the run says so. When the folder cannot be judged as a
/// whole, each listed file is judged on its own and the run says why.
/// </remarks>
internal sealed class FolderReviewer
{
    private static string UntrackedNote { get; } = "A file git does not track is not part of this review.";

    private static string SymbolsNote { get; } = "Code switched by a symbol was read with TRACE and DEBUG defined.";

    private static string ConstantLeftOut { get; } = "whether a const field is needed as a constant was left out";

    private static string LeftOutByTheWhole { get; } = "the reading of the whole folder leaves out (it leaves out every folder named bin or obj)";

    private static string FileSeparator { get; } = ": ";

    private static string[] BuildFolders { get; } = new string[] { "bin", "obj" };

    private readonly IFileSystem _fileSystem;
    private readonly IReadOnlyList<ILanguage> _languages;
    private readonly FileReviewer _fileReviewer;

    public FolderReviewer(IFileSystem fileSystem, IReadOnlyList<ILanguage> languages, FileReviewer fileReviewer)
    {
        _fileSystem = fileSystem;
        _languages = languages;
        _fileReviewer = fileReviewer;
    }

    public void Review(FolderReviewRequest request)
    {
        var code = new Dictionary<ICodeAnalysis, List<ListedCode>>();

        foreach(var change in request.Files)
        {
            var path = change.Path.Replace('\\', '/');
            var language = ReviewLanguages.OwnerOf(_languages, path);
            var analysis = language == null ? null : _fileReviewer.AnalysisOf(language);

            if(analysis == null || !analysis.JudgesFile(path))
            {
                ReviewOnItsOwn(change, request);
                continue;
            }

            if(!code.TryGetValue(analysis, out var listed))
            {
                listed = new List<ListedCode>();
                code.Add(analysis, listed);
            }

            listed.Add(new ListedCode(change, language, Path.Combine(request.TreeFolder, change.Path)));
        }

        foreach(var group in code)
        {
            JudgeCode(group.Key, group.Value, request);
        }
    }

    /// <summary>
    /// A project or solution file, or a file of a language that has no analysis: as in a review without a build.
    /// </summary>
    private void ReviewOnItsOwn(ChangedFile change, FolderReviewRequest request)
    {
        var file = new FileToReview(change.Path, Path.Combine(request.TreeFolder, change.Path)) { Change = change };

        _fileReviewer.Review(file, request.Rules, request.Run, request.TreeFolder);
    }

    private void JudgeCode(ICodeAnalysis analysis, List<ListedCode> listed, FolderReviewRequest request)
    {
        var readable = ReadAll(listed, request);

        if(readable.Count == 0)
            return;

        var folder = Path.GetFullPath(Path.Combine(request.TreeFolder, request.WholeFolder));
        var rules = RulesForFolder(readable[0], request.Rules);
        var projectFolders = request.Run.ProjectFoldersOf(readable[0].Language, _fileSystem);
        var projectFolder = projectFolders.FindForFolder(request.TreeFolder, folder);
        var onDisk = (HashSet<string>)null;

        try
        {
            onDisk = CodeTheWholeReads(analysis, readable[0].Language, folder);

            var whole = new List<ListedCode>();
            var leftOut = new List<ListedCode>();

            SplitByWhatTheWholeReads(readable, onDisk, whole, leftOut);

            if(whole.Count > 0)
                ReportFolderFindings(analysis.AnalyzeFolder(folder, projectFolder, rules), whole, request);

            JudgeLeftOut(analysis, leftOut, request);
        }
        catch(CodeReadException exception)
        {
            JudgeOneAtATime(analysis, readable, NameOfBrokenFile(exception, request) + " does not parse", request);
        }
        catch(AnalysisNotReadyException exception)
        {
            NotJudged(readable, exception.Message, request.Run);
            return;
        }
        catch(IOException exception)
        {
            JudgeOneAtATime(analysis, readable, "The folder could not be read as a whole (" + exception.Message + ")", request);
        }
        catch(UnauthorizedAccessException exception)
        {
            JudgeOneAtATime(analysis, readable, "The folder could not be read as a whole (" + exception.Message + ")", request);
        }

        NoteWhatWasRead(analysis, readable, onDisk, request);
    }

    /// <summary>
    /// The keys of the files of code under the folder that the analysis of the whole folder reads: it walks the folder as the
    /// file system's search does, leaving out every folder named bin or obj, a folder that is a link and a file that is a link.
    /// </summary>
    /// <exception cref="IOException">The folder cannot be listed.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not list the folder.</exception>
    private HashSet<string> CodeTheWholeReads(ICodeAnalysis analysis, ILanguage language, string folder)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);

        foreach(var ending in language.FileEndings)
        {
            // an ending is itself the name of a file of that ending, so the endings the analysis does not judge are not walked
            if(!analysis.JudgesFile(ending))
                continue;

            foreach(var path in _fileSystem.FindFiles(folder, ending, BuildFolders))
            {
                if(analysis.JudgesFile(path))
                    keys.Add(ListedCode.KeyOf(path));
            }
        }

        return keys;
    }

    private static void SplitByWhatTheWholeReads(List<ListedCode> readable, HashSet<string> onDisk, List<ListedCode> whole, List<ListedCode> leftOut)
    {
        foreach(var file in readable)
        {
            if(onDisk.Contains(ListedCode.KeyOf(file.FullPath)))
            {
                whole.Add(file);
            }
            else
            {
                leftOut.Add(file);
            }
        }
    }

    /// <summary>
    /// The listed files that the analysis of the whole folder does not read: each is judged on its own, as a review of named
    /// files does, and the run says so.
    /// </summary>
    private void JudgeLeftOut(ICodeAnalysis analysis, List<ListedCode> leftOut, FolderReviewRequest request)
    {
        if(leftOut.Count == 0)
            return;

        if(leftOut.Count == 1)
        {
            request.Run.AddNote($"{leftOut[0].ReportedPath} is in a folder that {LeftOutByTheWhole}, so it was judged on its own; {ConstantLeftOut}.");
        }
        else
        {
            request.Run.AddNote($"{leftOut.Count.ToString(CultureInfo.InvariantCulture)} files are in folders that {LeftOutByTheWhole}, so they were judged one at a time; {ConstantLeftOut}.");
        }

        JudgeEachAlone(analysis, leftOut, request);
    }

    /// <summary>
    /// Reads the text of each listed file and remembers it for the allow comments; a file that cannot be read is a failed
    /// file and is not judged.
    /// </summary>
    private List<ListedCode> ReadAll(List<ListedCode> listed, FolderReviewRequest request)
    {
        var readable = new List<ListedCode>();

        foreach(var file in listed)
        {
            var text = _fileReviewer.TryReadText(file.FullPath, file.ReportedPath, request.Run);

            if(text == null)
                continue;

            file.Text = text;
            request.Run.RememberSource(file.Language, new CodeFile(file.ReportedPath, file.Language.Id, text), file.Change.ChangedLines);
            readable.Add(file);
        }

        return readable;
    }

    /// <summary>
    /// The enabled rules of the language that its files can hold: the library does not apply the paths of a rule, so the
    /// caller keeps the findings of the files a rule is for.
    /// </summary>
    private static List<RuleDefinition> RulesForFolder(ListedCode sample, IReadOnlyList<RuleDefinition> rules)
    {
        var language = sample.Language;
        var chosen = new List<RuleDefinition>();

        foreach(var rule in rules)
        {
            if(rule.Enabled && string.CompareOrdinal(rule.Language, language.Id) == 0 && language.CanHoldArtifact(sample.ReportedPath, rule.ArtifactType))
                chosen.Add(rule);
        }

        return chosen;
    }

    /// <summary>
    /// Keeps the findings of the listed files whose rule is for the file, under the path in the repository, and gives each
    /// listed file its coverage.
    /// </summary>
    private static void ReportFolderFindings(IReadOnlyList<Finding> findings, List<ListedCode> readable, FolderReviewRequest request)
    {
        var ruleOf = RulesById(request.Rules);
        var ofFile = new Dictionary<string, List<Finding>>(StringComparer.Ordinal);

        foreach(var finding in findings)
        {
            if(finding.File == null)
                continue;

            var key = ListedCode.KeyOf(finding.File);

            if(!ofFile.TryGetValue(key, out var kept))
            {
                kept = new List<Finding>();
                ofFile.Add(key, kept);
            }

            kept.Add(finding);
        }

        foreach(var file in readable)
        {
            if(ofFile.TryGetValue(ListedCode.KeyOf(file.FullPath), out var found))
                request.Run.AddFindings(ForTheFile(found, file, ruleOf));

            request.Run.AddCoverage(file.ReportedPath, CoverageStatus.Reviewed, string.Empty);
        }
    }

    private static List<Finding> ForTheFile(List<Finding> found, ListedCode file, Dictionary<string, RuleDefinition> ruleOf)
    {
        var reported = new List<Finding>();

        foreach(var finding in found)
        {
            if(ruleOf.TryGetValue(finding.RuleId, out var rule) && !PathFilter.Matches(rule.Paths, file.ReportedPath))
                continue;

            reported.Add(finding.InFile(file.ReportedPath));
        }

        return reported;
    }

    private static Dictionary<string, RuleDefinition> RulesById(IReadOnlyList<RuleDefinition> rules)
    {
        var byId = new Dictionary<string, RuleDefinition>(StringComparer.Ordinal);

        foreach(var rule in rules)
        {
            byId.TryAdd(rule.Id, rule);
        }

        return byId;
    }

    /// <summary>
    /// The folder could not be judged as a whole: each listed file is judged alone, as a review of named files does, and the
    /// run says what stopped the whole.
    /// </summary>
    private void JudgeOneAtATime(ICodeAnalysis analysis, List<ListedCode> readable, string cause, FolderReviewRequest request)
    {
        request.Run.AddNote($"{cause}, so the files were judged one at a time; {ConstantLeftOut}.");

        JudgeEachAlone(analysis, readable, request);
    }

    private void JudgeEachAlone(ICodeAnalysis analysis, List<ListedCode> files, FolderReviewRequest request)
    {
        foreach(var file in files)
        {
            var rules = FileReviewer.ApplicableRules(request.Rules, file.Language, file.ReportedPath);
            var projectFolders = request.Run.ProjectFoldersOf(file.Language, _fileSystem);

            file.ProjectFolder = projectFolders.Find(request.TreeFolder, file.FullPath);

            JudgeAlone(analysis, file, rules, request.Run);
        }
    }

    private static void JudgeAlone(ICodeAnalysis analysis, ListedCode file, List<RuleDefinition> rules, ReviewRun run)
    {
        var path = file.ReportedPath;

        try
        {
            var reported = new List<Finding>();

            foreach(var finding in analysis.AnalyzeFile(file.FullPath, file.ProjectFolder, rules))
            {
                reported.Add(finding.InFile(path));
            }

            run.AddFindings(reported);
            run.AddCoverage(path, CoverageStatus.Reviewed, string.Empty);
        }
        catch(CodeReadException exception)
        {
            run.AddCoverage(path, CoverageStatus.Failed, FileReviewer.DoesNotParse(exception));
        }
        catch(AnalysisNotReadyException exception)
        {
            run.AddCoverage(path, CoverageStatus.Failed, "not judged: " + exception.Message);
        }
        catch(IOException exception)
        {
            run.AddCoverage(path, CoverageStatus.Failed, "cannot be read: " + exception.Message);
        }
        catch(UnauthorizedAccessException exception)
        {
            run.AddCoverage(path, CoverageStatus.Failed, "cannot be read: " + exception.Message);
        }
    }

    private static void NotJudged(List<ListedCode> readable, string reason, ReviewRun run)
    {
        foreach(var file in readable)
        {
            run.AddCoverage(file.ReportedPath, CoverageStatus.Failed, "not judged: " + reason);
        }
    }

    /// <summary>
    /// The file a syntax error is in, as the repository names it: the analysis starts its message with the full path.
    /// </summary>
    private static string NameOfBrokenFile(CodeReadException exception, FolderReviewRequest request)
    {
        var message = exception.Message.AsSpan();
        var end = message.IndexOf(FileSeparator.AsSpan());

        if(end < 0)
            return "A file";

        var full = message.Slice(0, end).ToString();

        return Path.GetRelativePath(request.TreeFolder, full).Replace('\\', '/');
    }

    /// <summary>
    /// What the person is told about what was read: code that a symbol switches, and a file git does not track among the files
    /// on disk, when they could be listed.
    /// </summary>
    private static void NoteWhatWasRead(ICodeAnalysis analysis, List<ListedCode> readable, HashSet<string> onDisk, FolderReviewRequest request)
    {
        foreach(var file in readable)
        {
            if(analysis.HasCodeSwitchedBySymbols(file.Text))
            {
                request.Run.AddNote(SymbolsNote);
                break;
            }
        }

        if(onDisk != null && HoldsAFileGitDoesNotList(readable, onDisk))
            request.Run.AddNote(UntrackedNote);
    }

    private static bool HoldsAFileGitDoesNotList(List<ListedCode> readable, HashSet<string> onDisk)
    {
        var listed = new HashSet<string>(StringComparer.Ordinal);

        foreach(var file in readable)
        {
            listed.Add(ListedCode.KeyOf(file.FullPath));
        }

        foreach(var key in onDisk)
        {
            if(!listed.Contains(key))
                return true;
        }

        return false;
    }
}