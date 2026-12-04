using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Structure;

namespace CF.Core.Services;

/// <summary>
/// Tries a rule on sample code, as a person sees it before saving the rule: pasted code, or the code of a file. The code is
/// judged by the language's analysis, the same one a review uses; only a project or a solution file is read by the language's
/// reader.
/// </summary>
internal sealed class SampleCodeTrial
{
    private readonly IFileSystem _fileSystem;
    private readonly IReadOnlyList<ILanguage> _languages;
    private readonly IReadOnlyList<ICodeAnalysis> _analyses;

    public SampleCodeTrial(IFileSystem fileSystem, IReadOnlyList<ILanguage> languages, IReadOnlyList<ICodeAnalysis> analyses)
    {
        _fileSystem = fileSystem;
        _languages = languages;
        _analyses = analyses;
    }

    /// <summary>
    /// Tries the rule on pasted code, which has no file.
    /// </summary>
    public RuleTryResult OnCode(RuleDefinition rule, string code)
    {
        var language = LanguageOf(rule);

        if(ReadsFileName(rule, language))
            return NeedsFileName(rule);

        var analysis = AnalysisOf(language);
        var refusal = analysis.WhyNotJudgedAlone(rule);

        if(refusal != null)
            return CannotBeTried(refusal);

        try
        {
            return Tried(analysis.JudgeFragment(code, rule));
        }
        catch(CodeReadException exception)
        {
            return DoesNotParse(exception);
        }
        catch(AnalysisNotReadyException exception)
        {
            return CannotBeTried(exception.Message);
        }
    }

    /// <summary>
    /// Tries the rule on the code of a file, which the rule's paths are matched against. A file below the folder of the
    /// settings file is read by its real path, and never through a link that leads outside that folder; the result names the
    /// file it judged, and what the reading of the file's project could not tell, as a review says it.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="settingsPath">The path of the settings file.</param>
    /// <param name="filePath">The path of the file.</param>
    /// <param name="repositoryFolder">The work folder of the repository the file is in; null when it is in no repository.</param>
    /// <exception cref="RuleChangeException">The file lies behind a link that leads outside the folder of the settings file,
    /// or cannot be read.</exception>
    public RuleTryResult OnFile(RuleDefinition rule, string settingsPath, string filePath, string repositoryFolder)
    {
        var full = RealFile(settingsPath, Path.GetFullPath(filePath));
        var shownName = ShownName(settingsPath, full);
        var notes = new List<string>();

        CheckReadable(full, shownName);

        var sample = new SampleFile(shownName, full, repositoryFolder);
        var result = OnReadableFile(rule, settingsPath, sample, notes);

        return new RuleTryResult
        {
            Status = result.Status,
            Verdicts = result.Verdicts,
            Reason = result.Reason,
            Line = result.Line,
            Column = result.Column,
            File = shownName,
            Notes = notes
        };
    }

    private RuleTryResult OnReadableFile(RuleDefinition rule, string settingsPath, SampleFile sample, List<string> notes)
    {
        var language = LanguageOf(rule);
        var analysis = AnalysisOf(language);
        var full = sample.FullPath;
        var shownName = sample.ShownName;

        if(language.OwnsFile(full) && !analysis.JudgesFile(full))
            return Outside(rule, shownName, OnProjectFile(rule, language, full, shownName));

        var refusal = analysis.WhyNotJudgedAlone(rule);

        if(refusal != null)
            return CannotBeTried(refusal);

        try
        {
            var project = FindProject(language, analysis, settingsPath, sample);
            var noteFolder = sample.RepositoryFolder == null ? Path.GetDirectoryName(Path.GetFullPath(settingsPath)) : sample.RepositoryFolder;

            notes.AddRange(ProjectNoteText.Of(project.Notes, noteFolder));

            return Outside(rule, shownName, Tried(analysis.JudgeFile(full, project, rule)));
        }
        catch(CodeReadException exception)
        {
            return DoesNotParse(exception);
        }
        catch(AnalysisNotReadyException exception)
        {
            return CannotBeTried(exception.Message);
        }
    }

    private string RealFile(string settingsPath, string full)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(settingsPath));

        if(folder == null)
            return full;

        var linked = _fileSystem.FollowLinks(folder, new List<string> { full })[0];

        if(linked.ReadError != null)
            throw new RuleChangeException($"The file '{ShownName(settingsPath, full)}' cannot be read: {linked.ReadError}");

        if(linked.Kind == LinkKind.Outside)
            throw new RuleChangeException($"The file '{ShownName(settingsPath, full)}' is not read: it lies behind the link {linked.Link}, which leads outside the folder of the settings file.");

        if(linked.Kind == LinkKind.Unknown)
            throw new RuleChangeException($"The file '{ShownName(settingsPath, full)}' is not read: it lies behind the link {linked.Link}, and where that link leads cannot be read.");

        if(linked.Kind == LinkKind.Inside)
            return Path.GetFullPath(linked.RealPath, folder);

        return full;
    }

    private void CheckReadable(string full, string shownName)
    {
        try
        {
            _fileSystem.OpenRead(full).Dispose();
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            throw new RuleChangeException($"The file '{shownName}' cannot be read: {exception.Message}");
        }
    }

    // the project of the file is read from the working folder as a review of the file reads it, no higher than the
    // repository's folder; a file in no repository has its project looked for no higher than the folder of the settings
    // file, and nothing above the project's folder is read
    private ProjectContext FindProject(ILanguage language, ICodeAnalysis analysis, string settingsPath, SampleFile sample)
    {
        var folders = new ProjectFolders(new WorkFolderFileStore(_fileSystem), language.Toolchain);
        var projects = new ProjectContexts(folders, analysis);
        var full = sample.FullPath;

        if(sample.RepositoryFolder != null)
            return projects.ForFile(sample.RepositoryFolder, full);

        var settingsFolder = Path.GetDirectoryName(Path.GetFullPath(settingsPath));
        var projectFolder = settingsFolder == null ? null : folders.Find(settingsFolder, full);

        return projects.ForFile(projectFolder == null ? Path.GetDirectoryName(full) : projectFolder, full);
    }

    private RuleTryResult OnProjectFile(RuleDefinition rule, ILanguage language, string full, string shownName)
    {
        try
        {
            var file = new CodeFile(shownName, language.Id, _fileSystem.ReadAllText(full));
            var artifacts = language.Reader.Read(file);

            if(MeaningNeeds.Has(rule, language))
                return CannotBeTried("the rule asks what only an evaluated project knows");

            return Tried(RuleTrial.Judge(rule, artifacts));
        }
        catch(CodeReadException exception)
        {
            return DoesNotParse(exception);
        }
    }

    // the rule's paths are matched against the path of the file from the folder of the settings file, with forward slashes
    private static RuleTryResult Outside(RuleDefinition rule, string shownName, RuleTryResult result)
    {
        if(result.Status != TryStatus.Tried || PathFilter.Matches(rule.Paths, shownName))
            return result;

        var verdicts = new List<ArtifactVerdict>(result.Verdicts.Count);

        foreach(var verdict in result.Verdicts)
        {
            verdicts.Add(new ArtifactVerdict(TryOutcome.NotCovered, verdict.Span, "the file is outside the paths of the rule"));
        }

        return Tried(verdicts);
    }

    private static string ShownName(string settingsPath, string full)
    {
        var folder = Path.GetDirectoryName(settingsPath);

        if(string.IsNullOrEmpty(folder))
            return full.Replace('\\', '/');

        return Path.GetRelativePath(folder, full).Replace('\\', '/');
    }

    private ILanguage LanguageOf(RuleDefinition rule)
    {
        var language = RuleLanguages.Find(_languages, rule.Language);

        if(language == null)
            throw new InvalidOperationException($"The product has no language '{rule.Language}'.");

        return language;
    }

    private ICodeAnalysis AnalysisOf(ILanguage language)
    {
        foreach(var analysis in _analyses)
        {
            if(string.CompareOrdinal(analysis.LanguageId, language.Id) == 0)
                return analysis;
        }

        throw new InvalidOperationException($"The product has no code analysis for '{language.Id}'.");
    }

    private static bool ReadsFileName(RuleDefinition rule, ILanguage language)
    {
        var artifactType = language.Catalog.FindArtifactType(rule.ArtifactType);

        if(artifactType == null)
            return false;

        return AskReadsFileName(rule.Where, artifactType) || AskReadsFileName(rule.Require, artifactType);
    }

    private static bool AskReadsFileName(IReadOnlyList<RuleCondition> conditions, ArtifactType artifactType)
    {
        foreach(var condition in conditions)
        {
            var property = artifactType.FindProperty(condition.PropertyName);

            if(property != null && property.ReadsFileName)
                return true;
        }

        return false;
    }

    private static RuleTryResult NeedsFileName(RuleDefinition rule)
    {
        return new RuleTryResult
        {
            Status = TryStatus.NeedsFileName,
            Verdicts = Array.Empty<ArtifactVerdict>(),
            Reason = $"This rule reads the file's name, so it cannot be tried on pasted code. Try it on a file with commitfence rules try {rule.Id} <file>."
        };
    }

    private static RuleTryResult CannotBeTried(string reason)
    {
        return new RuleTryResult
        {
            Status = TryStatus.CannotBeTried,
            Verdicts = new List<ArtifactVerdict>(),
            Reason = reason
        };
    }

    private static RuleTryResult DoesNotParse(CodeReadException exception)
    {
        return new RuleTryResult
        {
            Status = TryStatus.DoesNotParse,
            Verdicts = new List<ArtifactVerdict>(),
            Reason = exception.Message,
            Line = exception.Line,
            Column = exception.Column
        };
    }

    private static RuleTryResult Tried(IReadOnlyList<ArtifactVerdict> verdicts)
    {
        return new RuleTryResult
        {
            Status = TryStatus.Tried,
            Verdicts = verdicts,
            Reason = string.Empty
        };
    }
}