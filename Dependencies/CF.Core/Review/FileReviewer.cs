using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Structure;

namespace CF.Core.Review;

/// <summary>
/// Reviews one source file: finds the language that owns it, reads it into artifacts and applies the syntax rules.
/// </summary>
/// <remarks>
/// A file of code goes to the analysis of its language, when there is one, and is not read into artifacts here; any other
/// file is read as it is written. Whatever cannot be done is recorded in the run as a file that was not reviewed.
/// </remarks>
public sealed class FileReviewer
{
    private readonly IFileSystem _fileSystem;
    private readonly IReadOnlyList<ILanguage> _languages;
    private readonly IReadOnlyList<ICodeAnalysis> _analyses;

    /// <summary>
    /// Creates the reviewer.
    /// </summary>
    /// <param name="fileSystem">The source file reader.</param>
    /// <param name="languages">The supported languages in ownership priority order.</param>
    /// <param name="analyses">What judges the code of a language, one for each language that has one.</param>
    public FileReviewer(IFileSystem fileSystem, IReadOnlyList<ILanguage> languages, IReadOnlyList<ICodeAnalysis> analyses)
    {
        _fileSystem = fileSystem;
        _languages = languages;
        _analyses = analyses;
    }

    /// <summary>
    /// The analysis that judges the code of the language, when it has one.
    /// </summary>
    /// <param name="language">The language.</param>
    /// <returns>The analysis, or null.</returns>
    internal ICodeAnalysis AnalysisOf(ILanguage language)
    {
        foreach(var analysis in _analyses)
        {
            if(string.CompareOrdinal(analysis.LanguageId, language.Id) == 0)
                return analysis;
        }

        return null;
    }

    /// <summary>
    /// Reviews the file.
    /// </summary>
    /// <remarks>
    /// A file of code is judged by the analysis of its language; any other file that a rule is about is read as it is
    /// written. The change of the file is null for a file named on the command line. The project of a file of code is looked
    /// for between the file and the repository's folder, never above it, in the store of the change under review.
    /// </remarks>
    /// <param name="file">The file to review.</param>
    /// <param name="rules">The active rules.</param>
    /// <param name="run">The run that collects what is found.</param>
    /// <param name="repositoryFolder">The full path of the folder the search for the file's project file stops at.</param>
    internal void Review(FileToReview file, IReadOnlyList<RuleDefinition> rules, ReviewRun run, string repositoryFolder)
    {
        var change = file.Change;
        var path = file.ReportedPath.Replace('\\', '/');
        var language = ReviewLanguages.OwnerOf(_languages, path);

        if(language == null)
        {
            run.AddCoverage(path, CoverageStatus.Skipped, "no language of the product owns this kind of file");
            return;
        }

        if(language.ReadsOnlyWithApplicableRules(path) && !HasApplicableRule(rules, language, path))
        {
            run.AddCoverage(path, CoverageStatus.Reviewed, string.Empty);
            return;
        }

        var content = file.HasTextGiven ? file.TextGiven : TryReadText(file.ReadPath, path, run);

        if(content == null)
            return;

        var codeFile = new CodeFile(path, language.Id, content);

        run.RememberSource(language, codeFile, change == null ? null : change.ChangedLines);

        var analysis = AnalysisOf(language);

        if(analysis != null && analysis.JudgesFile(path))
        {
            var applicable = ApplicableRules(rules, language, path);

            var projects = run.ProjectsOf(language, analysis, _fileSystem);
            var project = ProjectOf(file, projects, repositoryFolder, run);
            var request = new CodeAnalysisRequest
            {
                File = file,
                Code = codeFile,
                Analysis = analysis,
                Rules = applicable,
                Project = project,
                IsNamedFile = IsNamedFile(file, run)
            };

            request.PrepareStyle(projects, repositoryFolder);
            JudgeWithAnalysis(request, run);

            return;
        }

        var artifacts = TryReadArtifacts(language, codeFile, run);

        if(artifacts == null)
            return;

        var findings = SyntaxRules.Evaluate(rules, language, artifacts);

        run.AddFindings(change == null ? findings : ReachFilter.Keep(findings, change));
        AddCoverage(language, codeFile, run);
    }

    /// <summary>
    /// Reviews a changed file of the working folder whose text the caller read once, for a review of changes not yet staged:
    /// the analysis judges that text as the file at its place in the working folder, its name and folder included, and the
    /// allow comments and the quoted lines use the same text; the file is never opened again, the findings are kept to the
    /// lines of the change and reported under the file's path, and the project is looked for from the file's place in the
    /// working folder, in the store of the run.
    /// </summary>
    /// <param name="file">The file, as <see cref="FileToReview.CapturedFromWorkingFolder" /> makes it.</param>
    /// <param name="rules">The active rules.</param>
    /// <param name="run">The run that collects what is found.</param>
    /// <param name="repositoryFolder">The full path of the folder the search for the file's project file stops at.</param>
    /// <exception cref="ArgumentException">The file has no text read from the working folder, no change, or a text from git.</exception>
    internal void ReviewCapturedWorkingFile(FileToReview file, IReadOnlyList<RuleDefinition> rules, ReviewRun run, string repositoryFolder)
    {
        ArgumentNullException.ThrowIfNull(file);

        if(!IsCapturedWorkingFile(file))
            throw new ArgumentException("The file must hold the text read from the working folder and its change, and no text from git.", nameof(file));

        Review(file, rules, run, repositoryFolder);
    }

    // a file of a change, a text the review was given and a file of a whole folder are never named files
    private static bool IsNamedFile(FileToReview file, ReviewRun run)
    {
        if(file.Change != null || file.HasTextGiven)
            return false;

        return !run.Scope.HasValue && !run.ReviewsFolder;
    }

    private static bool IsCapturedWorkingFile(FileToReview file)
    {
        if(file.TextFromWorkingFolder == null || file.TextFromGit != null)
            return false;

        return file.Change != null;
    }

    /// <summary>
    /// The project of a file, read from the store of the change under review whether the file's text comes from git or from
    /// the working folder; its notes go to the run.
    /// </summary>
    private static ProjectContext ProjectOf(FileToReview file, ProjectContexts projects, string repositoryFolder, ReviewRun run)
    {
        if(repositoryFolder == null)
            return null;

        var project = projects.ForFile(repositoryFolder, file.ReadPath);

        run.AddProjectNotes(project.Notes, repositoryFolder);

        return project;
    }

    /// <summary>
    /// Reviews the whole of a folder on command: see <see cref="FolderReviewer" />.
    /// </summary>
    /// <param name="request">The files git lists, where they are read and the rules.</param>
    internal void ReviewFolder(FolderReviewRequest request)
    {
        new FolderReviewer(_fileSystem, _languages, this).Review(request);
    }

    /// <summary>
    /// The file judged by the analysis alone: what its code breaks of the rules that apply to it, and of the style its
    /// .editorconfig files ask for, kept to the lines of the change when the review has one. A file whose style could not be
    /// checked is judged by the rules and recorded once as not reviewed.
    /// </summary>
    private static void JudgeWithAnalysis(CodeAnalysisRequest request, ReviewRun run)
    {
        if(request.File.TextFromGit != null)
            run.NoteFileJudgedAsGitHolds();

        var findings = TryAnalyze(request, run);

        if(findings == null)
            return;

        var change = request.File.Change;
        var reported = new List<Finding>();

        foreach(var finding in findings)
        {
            reported.Add(finding.InFile(request.Code.Path));
        }

        run.AddFindings(change == null ? reported : ReachFilter.Keep(reported, change));
        AddAnalysisCoverage(request, run);
    }

    // one entry for a file: what kept a part of it from being judged, or that it was reviewed
    private static void AddAnalysisCoverage(CodeAnalysisRequest request, ReviewRun run)
    {
        var reason = request.StyleFailure;

        if(request.Analysis.HasCodeSwitchedBySymbols(request.Code.Content))
        {
            var readInPart = "read in part: code switched by a symbol may not have been judged";

            reason = reason == null ? readInPart : reason + "; " + readInPart;
        }

        var status = reason == null ? CoverageStatus.Reviewed : CoverageStatus.Failed;

        run.AddCoverage(request.Code.Path, status, reason == null ? string.Empty : reason);
    }

    private static IReadOnlyList<Finding> TryAnalyze(CodeAnalysisRequest request, ReviewRun run)
    {
        var path = request.Code.Path;

        try
        {
            if(request.Style != null)
                return AnalyzeWithStyle(request, run);

            // what git holds is another version than the working folder: it is judged as code with no file
            if(request.File.TextFromGit != null)
                return request.Analysis.AnalyzeFragment(request.Code.Content, request.Project, request.Rules);

            // the text read once, by the caller or here for a named file, is judged as the file at its place, not opened again
            if(request.IsNamedFile || request.File.TextFromWorkingFolder != null)
                return request.Analysis.AnalyzeFile(request.File.ReadPath, request.Code.Content, request.Project, request.Rules);

            return request.Analysis.AnalyzeFile(request.File.ReadPath, request.Project, request.Rules);
        }
        catch(CodeReadException exception)
        {
            run.AddCoverage(path, CoverageStatus.Failed, DoesNotParse(exception));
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

        return null;
    }

    // the rules and the style checks in one reading; a check left out of this text is said once, under the file's path
    private static IReadOnlyList<Finding> AnalyzeWithStyle(CodeAnalysisRequest request, ReviewRun run)
    {
        var findings = request.Style.AnalyzeFile(request.StyleFile, request.Project, request.Rules, out var note);

        if(note != null)
            run.AddNote($"{request.Code.Path}: {note}.");

        AddStyleNotes(request.Style, run);

        return findings;
    }

    /// <summary>
    /// Says what the style checks noted about the review as a whole; a sentence the run already has is not said again.
    /// </summary>
    /// <param name="style">The style checks, after they analyzed a file or a folder; null when none were prepared.</param>
    /// <param name="run">The run that collects the notes.</param>
    internal static void AddStyleNotes(IEditorConfigReview style, ReviewRun run)
    {
        if(style == null)
            return;

        foreach(var note in style.Notes)
        {
            run.AddNote(note);
        }
    }

    /// <summary>
    /// The coverage reason of a file whose code cannot be parsed.
    /// </summary>
    /// <param name="exception">What the reader said.</param>
    /// <returns>The reason, with the place of the first error when it is known.</returns>
    internal static string DoesNotParse(CodeReadException exception)
    {
        var place = !exception.Line.HasValue ? string.Empty : $" at line {exception.Line}, column {exception.Column}";

        return $"does not parse{place}: {exception.Message}";
    }

    /// <summary>
    /// A file read with no symbol defined is read in part when it holds
    /// conditional sections: the review is then incomplete, never a pass.
    /// </summary>
    private static void AddCoverage(ILanguage language, CodeFile codeFile, ReviewRun run)
    {
        if(language.Reader.HasConditionalSections(codeFile))
        {
            run.AddCoverage(codeFile.Path, CoverageStatus.Failed, "read in part: code switched by a symbol was not read");
        }
        else
        {
            run.AddCoverage(codeFile.Path, CoverageStatus.Reviewed, string.Empty);
        }
    }

    /// <summary>
    /// The text of a file, or nothing when it cannot be read, which is then recorded in the run as a failed file.
    /// </summary>
    /// <param name="readPath">The path the text is read from.</param>
    /// <param name="path">The path the file is reported under.</param>
    /// <param name="run">The run that records a failure.</param>
    /// <returns>The text, or null.</returns>
    internal string TryReadText(string readPath, string path, ReviewRun run)
    {
        try
        {
            return _fileSystem.ReadAllText(readPath);
        }
        catch(IOException exception)
        {
            run.AddCoverage(path, CoverageStatus.Failed, "cannot be read: " + exception.Message);
        }
        catch(UnauthorizedAccessException exception)
        {
            run.AddCoverage(path, CoverageStatus.Failed, "cannot be read: " + exception.Message);
        }

        return null;
    }

    /// <summary>
    /// The file read with no symbol defined, as it is written, or nothing when it does not parse, which is then recorded in
    /// the run as a failed file.
    /// </summary>
    private static IReadOnlyList<Artifact> TryReadArtifacts(ILanguage language, CodeFile file, ReviewRun run)
    {
        try
        {
            return language.Reader.Read(file);
        }
        catch(CodeReadException exception)
        {
            run.AddCoverage(file.Path, CoverageStatus.Failed, DoesNotParse(exception));
            return null;
        }
    }

    private static bool HasApplicableRule(IReadOnlyList<RuleDefinition> rules, ILanguage language, string path)
    {
        foreach(var rule in rules)
        {
            if(AppliesToFile(rule, language, path))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The rules that apply to a file: enabled, of the language, for an artifact the file can hold, and with paths that hold it.
    /// </summary>
    /// <param name="rules">The active rules.</param>
    /// <param name="language">The language that owns the file.</param>
    /// <param name="path">The path of the file in the repository.</param>
    /// <returns>The rules that apply.</returns>
    internal static List<RuleDefinition> ApplicableRules(IReadOnlyList<RuleDefinition> rules, ILanguage language, string path)
    {
        var applicable = new List<RuleDefinition>();

        foreach(var rule in rules)
        {
            if(AppliesToFile(rule, language, path))
                applicable.Add(rule);
        }

        return applicable;
    }

    private static bool AppliesToFile(RuleDefinition rule, ILanguage language, string path)
    {
        return rule.Enabled
            && string.CompareOrdinal(rule.Language, language.Id) == 0
            && language.CanHoldArtifact(path, rule.ArtifactType)
            && PathFilter.Matches(rule.Paths, path);
    }
}