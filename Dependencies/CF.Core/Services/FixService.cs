using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Fixes;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;

namespace CF.Core.Services;

/// <summary>
/// Prepares the fix of one rule in one file from the working file as it is now, and applies a prepared fix to that file.
/// </summary>
/// <remarks>
/// A fix is made in memory: the file is read once, its bytes are the before of the fix, and the text the language is given
/// is decoded from those same bytes. Nothing is copied, cached or locked, and no program is started.
/// </remarks>
public sealed class FixService : IFixService
{
    private readonly IFileSystem _files;
    private readonly IReadOnlyList<ILanguage> _languages;
    private readonly IReadOnlyList<ICodeAnalysis> _analyses;
    private readonly SettingsFile _settings;

    /// <summary>Creates the service that prepares and applies fixes.</summary>
    /// <param name="files">The file system used to read and update source.</param>
    /// <param name="languages">The languages of the product, which own the files and read the settings.</param>
    /// <param name="analyses">What fixes the code of a language, one for each language that has one.</param>
    public FixService(IFileSystem files, IReadOnlyList<ILanguage> languages, IReadOnlyList<ICodeAnalysis> analyses)
    {
        _files = files;
        _languages = languages;
        _analyses = analyses;
        _settings = new SettingsFile(files, new SettingsReader(languages));
    }

    private static string ChangedFile { get; } = "The file changed after the fix was prepared. Prepare the fix again.";

    /// <inheritdoc />
    public bool CanFix(RuleDefinition rule)
    {
        var analysis = AnalysisOf(rule.Language);

        return analysis != null && analysis.CanFix(rule);
    }

    /// <inheritdoc />
    public FixAnswer SuggestFix(FixRequest request)
    {
        var linked = Follow(request.Repository.WorkFolder, request.File);
        var work = new FixWork { Request = ByRealPath(request, linked) };
        var refusal = FindRule(work);

        if(refusal != null)
            return refusal;

        refusal = ReadFile(work, linked);

        if(refusal != null)
            return refusal;

        return Prepare(work);
    }

    private static FixAnswer Refuse(string sentence)
    {
        return new FixAnswer(reason: sentence);
    }

    // a file reached through a link that ends inside the working folder is fixed, and named, by its real path
    private static FixRequest ByRealPath(FixRequest request, LinkedPath linked)
    {
        if(linked == null || linked.Kind != LinkKind.Inside)
            return request;

        return new FixRequest(request.Repository, request.RuleId, linked.RealPath) { SettingsPath = request.SettingsPath };
    }

    private FixAnswer FindRule(FixWork work)
    {
        var request = work.Request;
        var folder = request.Repository.WorkFolder;
        var settingsPath = request.SettingsPath == null ? SettingsFileName.PathIn(folder) : request.SettingsPath;
        var settings = (RuleSettings)null;

        try
        {
            settings = _settings.Read(settingsPath, folder);
        }
        catch(SettingsException exception)
        {
            return new FixAnswer(reason: FixSentences.Because(SettingsFileName.FormatError(settingsPath, exception))) { SettingsProblem = true };
        }

        work.Rule = ActiveRule(settings.ActiveRules, request.RuleId);

        if(work.Rule == null)
            return Refuse(FixSentences.NoSuchRule(request.RuleId));

        if(!AnalysisOf(work.Rule.Language).CanFix(work.Rule))
            return Refuse(FixSentences.NoWriter);

        work.Language = ReviewLanguages.OwnerOf(_languages, request.File);
        work.Analysis = work.Language == null ? null : AnalysisOf(work.Language.Id);

        if(work.Analysis == null || !work.Analysis.JudgesFile(request.File) || !Covers(work, settings.ActiveRules))
            return Refuse(FixSentences.NotCovered);

        return null;
    }

    private RuleDefinition ActiveRule(IReadOnlyList<RuleDefinition> active, string ruleId)
    {
        foreach(var rule in active)
        {
            if(string.CompareOrdinal(rule.Id, ruleId) == 0 && AnalysisOf(rule.Language) != null)
                return rule;
        }

        return null;
    }

    // the rules that apply to the file, as a review picks them; the others are the ones the fix must not break
    private static bool Covers(FixWork work, IReadOnlyList<RuleDefinition> active)
    {
        var applicable = FileReviewer.ApplicableRules(active, work.Language, work.Request.File);
        var others = new List<RuleDefinition>();
        var covered = false;

        foreach(var rule in applicable)
        {
            if(string.CompareOrdinal(rule.Id, work.Rule.Id) == 0)
            {
                covered = true;
            }
            else
            {
                others.Add(rule);
            }
        }

        work.ApplicableRules = others;

        return covered;
    }

    private ICodeAnalysis AnalysisOf(string languageId)
    {
        foreach(var analysis in _analyses)
        {
            if(string.CompareOrdinal(analysis.LanguageId, languageId) == 0)
                return analysis;
        }

        return null;
    }

    private FixAnswer ReadFile(FixWork work, LinkedPath linked)
    {
        var refusal = Refusal(linked);

        if(refusal != null)
            return Refuse(refusal);

        var path = FullPathIn(work.Request.Repository.WorkFolder, work.Request.File);

        work.Path = path;

        try
        {
            work.Bytes = ReadBytes(path);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return Refuse(FixSentences.Because("the file cannot be read: " + exception.Message));
        }

        work.Encoding = FileEncoding.TryRead(work.Bytes);

        return work.Encoding == null ? Refuse(FixSentences.UnknownEncoding) : null;
    }

    // the notes of the file's project come with the answer, whether a fix is found or not
    private FixAnswer Prepare(FixWork work)
    {
        var project = ProjectOf(work);
        var notes = ProjectNoteText.Of(project.Notes, Path.GetFullPath(work.Request.Repository.WorkFolder));
        var code = CodeOf(work, project);
        var fixedCode = (FixedCode)null;

        try
        {
            fixedCode = work.Analysis.FixFile(code, work.Rule);
        }
        catch(AnalysisNotReadyException exception)
        {
            return Refuse(FixSentences.Because(exception.Message)) with { Notes = notes };
        }

        if(fixedCode.Fixed.Count == 0)
            return Refuse(NothingFixed(fixedCode)) with { Notes = notes };

        return new FixAnswer(Preview(work, fixedCode)) { Notes = notes };
    }

    private static CodeToFix CodeOf(FixWork work, ProjectContext project)
    {
        var text = work.Encoding.Text;
        var comments = ExemptionFilter.Read(work.Language, new CodeFile(work.Request.File, work.Language.Id, text));

        return new CodeToFix
        {
            Path = work.Path,
            Text = text,
            Project = project,
            LinesToLeaveAlone = ExemptionFilter.LinesSetAside(comments, work.Rule.Id),
            ActiveRules = work.ApplicableRules
        };
    }

    // the project of the file is looked for between the file and the repository's folder, and read as a review reads it
    private ProjectContext ProjectOf(FixWork work)
    {
        var root = Path.GetFullPath(work.Request.Repository.WorkFolder);
        var folders = new ProjectFolders(new WorkFolderFileStore(_files), work.Language.Toolchain);

        return new ProjectContexts(folders, work.Analysis).ForFile(root, work.Path);
    }

    private static string NothingFixed(FixedCode fixedCode)
    {
        if(fixedCode.NotFixed.Count == 0)
            return FixSentences.NothingToFix;

        return FixSentences.NotFixedPlaces(fixedCode.NotFixed[0].Reason, fixedCode.NotFixed.Count - 1);
    }

    private static Fix Preview(FixWork work, FixedCode fixedCode)
    {
        var request = work.Request;
        var before = work.Encoding.Text;
        var patch = LinePatch.Build(request.File, before, fixedCode.Text);
        var changes = new List<string>();

        if(fixedCode.Changes != null)
            changes.AddRange(fixedCode.Changes);

        return new Fix(work.Bytes, work.Encoding.Encode(fixedCode.Text))
        {
            Repository = request.Repository,
            File = request.File,
            RuleId = work.Rule.Id,
            Patch = patch,
            ByteChanges = patch.Length == 0 ? FixSentences.LineEndingsOnly : string.Empty,
            PlacesFixed = fixedCode.Fixed.Count,
            NotFixed = fixedCode.NotFixed,
            Changes = changes
        };
    }

    /// <inheritdoc />
    public FixApplied ApplyFix(Fix fix)
    {
        try
        {
            var folder = fix.Repository.WorkFolder;

            if(!TryFileIn(folder, fix.File, out var path) || !Matches(path, fix.Before))
                return new FixApplied(ChangedFile) { FileChanged = true };

            return Replace(fix, path);
        }
        catch(Exception exception) when(IsFileError(exception))
        {
            return new FixApplied(exception.Message);
        }
    }

    private static bool IsFileError(Exception exception)
    {
        return exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is TimeoutException;
    }

    private FixApplied Replace(Fix fix, string path)
    {
        var temporaryPath = path + $".{Guid.NewGuid():N}.new";

        _files.WriteNewFile(temporaryPath, fix.After.Span);

        var applied = TryReplace(fix, path, temporaryPath);

        return applied.Succeeded ? applied : DeleteTemporary(applied, temporaryPath);
    }

    private FixApplied TryReplace(Fix fix, string path, string temporaryPath)
    {
        try
        {
            if(!TryFileIn(fix.Repository.WorkFolder, fix.File, out _) || !Matches(path, fix.Before))
                return new FixApplied(ChangedFile) { FileChanged = true };

            _files.ReplaceFile(temporaryPath, path);

            return new FixApplied();
        }
        catch(Exception exception) when(IsFileError(exception))
        {
            return new FixApplied(exception.Message);
        }
    }

    // a deletion that fails never hides why the file was not replaced: the answer keeps that reason and names the leftover
    private FixApplied DeleteTemporary(FixApplied failure, string temporaryPath)
    {
        try
        {
            _files.DeleteFile(temporaryPath);

            return failure;
        }
        catch(Exception exception) when(IsFileError(exception))
        {
            var reason = failure.Reason.Trim().TrimEnd('.');

            return new FixApplied($"{reason}. The temporary file {Path.GetFileName(temporaryPath)} was left behind.") { FileChanged = failure.FileChanged };
        }
    }

    private bool Matches(string path, ReadOnlyMemory<byte> expected)
    {
        return _files.FileExists(path) && ReadBytes(path).AsSpan().SequenceEqual(expected.Span);
    }

    private byte[] ReadBytes(string path)
    {
        using(var input = _files.OpenRead(path))
        {
            using(var bytes = new MemoryStream())
            {
                input.CopyTo(bytes);
                return bytes.ToArray();
            }
        }
    }

    private static string Refusal(LinkedPath linked)
    {
        if(linked == null)
            return FixSentences.OutsideFolder;

        if(linked.ReadError != null)
            return FixSentences.Because("the file cannot be read: " + linked.ReadError);

        if(linked.Kind == LinkKind.Outside)
            return FixSentences.BehindLinkOutside(linked.Link);

        if(linked.Kind == LinkKind.Unknown)
            return FixSentences.BehindUnreadableLink(linked.Link);

        return null;
    }

    // a prepared fix names the file by its real path: a file reached through a link by then has changed where it lies
    private bool TryFileIn(string folder, string file, out string path)
    {
        var linked = Follow(folder, file);

        path = linked != null && linked.Kind == LinkKind.None ? FullPathIn(folder, file) : null;

        return path != null;
    }

    // whether the file passes through a link, and where it ends; nothing when it is not a plain path below the working folder
    private LinkedPath Follow(string folder, string file)
    {
        if(!IsPlainPathIn(folder, file))
            return null;

        return _files.FollowLinks(Path.GetFullPath(folder), new List<string> { file })[0];
    }

    private static string FullPathIn(string folder, string file)
    {
        return Path.GetFullPath(file, Path.GetFullPath(folder));
    }

    private static bool IsPlainPathIn(string folder, string file)
    {
        if(Path.IsPathRooted(file) || file.Length == 0)
            return false;

        var root = Path.GetFullPath(folder);
        var relative = Path.GetRelativePath(root, Path.GetFullPath(file, root)).Replace(Path.DirectorySeparatorChar, '/');

        return string.Equals(relative, file, StringComparison.Ordinal) && HasPlainSegments(relative.AsSpan());
    }

    private static bool HasPlainSegments(ReadOnlySpan<char> remaining)
    {
        while(!remaining.IsEmpty)
        {
            var separator = remaining.IndexOf('/');
            var part = separator < 0 ? remaining : remaining.Slice(0, separator);

            if(part.SequenceEqual(".") || part.SequenceEqual("..") || part.Contains(':'))
                return false;

            remaining = separator < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(separator + 1);
        }

        return true;
    }
}