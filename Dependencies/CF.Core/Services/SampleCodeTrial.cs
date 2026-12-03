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
    /// file it judged.
    /// </summary>
    /// <exception cref="RuleChangeException">The file lies behind a link that leads outside the folder of the settings file,
    /// or cannot be read.</exception>
    public RuleTryResult OnFile(RuleDefinition rule, string settingsPath, string filePath)
    {
        var full = RealFile(settingsPath, Path.GetFullPath(filePath));
        var shownName = ShownName(settingsPath, full);

        CheckReadable(full, shownName);

        var result = OnReadableFile(rule, settingsPath, full, shownName);

        return new RuleTryResult
        {
            Status = result.Status,
            Verdicts = result.Verdicts,
            Reason = result.Reason,
            Line = result.Line,
            Column = result.Column,
            File = shownName
        };
    }

    private RuleTryResult OnReadableFile(RuleDefinition rule, string settingsPath, string full, string shownName)
    {
        var language = LanguageOf(rule);
        var analysis = AnalysisOf(language);

        if(language.OwnsFile(full) && !analysis.JudgesFile(full))
            return Outside(rule, shownName, OnProjectFile(rule, language, full, shownName));

        var refusal = analysis.WhyNotJudgedAlone(rule);

        if(refusal != null)
            return CannotBeTried(refusal);

        try
        {
            var projectFolder = FindProjectFolder(language, settingsPath, full);

            return Outside(rule, shownName, Tried(analysis.JudgeFile(full, projectFolder, rule)));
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

    // the folder of the settings file is the repository's folder: the project of the file is looked for no higher than there
    private string FindProjectFolder(ILanguage language, string settingsPath, string full)
    {
        var repositoryFolder = Path.GetDirectoryName(Path.GetFullPath(settingsPath));

        if(repositoryFolder == null)
            return null;

        return new ProjectFolders(_fileSystem, language.Toolchain).Find(repositoryFolder, full);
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