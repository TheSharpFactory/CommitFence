using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// Reviews named files against the rules of a settings file, as they lie in a folder.
/// </summary>
/// <remarks>
/// Each file of code of a language that has an analysis is judged by it, from the file alone, as in a review of staged
/// files; the rules such a file cannot answer are not judged, and not listed. The structure rules this version does not
/// judge are reported as not run, unless the review is quick. A file that holds conditional sections is read in part, so
/// the review is incomplete. A file below the folder of the settings file that lies behind a link is judged under its own
/// path, and not at all when the link leads outside that folder; a file named twice is judged once. A file in a built-in
/// folder or one the settings leave out, by the path it was named by or by its own path behind a link, is not read; only how
/// many are is said.
/// The folders left out are relative to the top folder of the git repository when one is found, wherever the settings file
/// lies, and to the folder of the settings file otherwise.
/// </remarks>
public sealed class NamedFilesReview
{
    private readonly IClock _clock;
    private readonly SettingsInTree _settings;
    private readonly FileReviewer _fileReviewer;
    private readonly IFileSystem _fileSystem;

    /// <summary>
    /// Creates the review.
    /// </summary>
    /// <param name="clock">The clock used to measure the review.</param>
    /// <param name="settings">The reader for the review settings.</param>
    /// <param name="fileReviewer">The reviewer for each named file.</param>
    /// <param name="fileSystem">Says which named files lie behind a symbolic link or a junction.</param>
    public NamedFilesReview(IClock clock, SettingsInTree settings, FileReviewer fileReviewer, IFileSystem fileSystem)
    {
        _clock = clock;
        _settings = settings;
        _fileReviewer = fileReviewer;
        _fileSystem = fileSystem;
    }

    /// <summary>
    /// Reviews the files. A file that cannot be read, or does not parse, makes the result incomplete.
    /// </summary>
    /// <param name="settingsPath">The path of the settings file.</param>
    /// <param name="files">The named files to review.</param>
    /// <param name="quick">Whether the review was asked quick.</param>
    /// <param name="findRepository">Finds the git repository the excluded folders are relative to; asked once, and only when a
    /// file may lie in one: the settings exclude a folder, a path has a part named like a built-in folder, leaves the folder
    /// of the settings file or passes through a link, or that folder is itself reached through a link. Null, or an answer of
    /// null, leaves them relative to the folder of the settings file.</param>
    /// <returns>The findings, coverage and outcome of the review.</returns>
    /// <exception cref="Rules.Settings.SettingsException">The settings file is missing or wrong.</exception>
    public ReviewResult Review(string settingsPath, IReadOnlyList<FileToReview> files, bool quick = false, Func<RepositoryLocation> findRepository = null)
    {
        var started = _clock.Now;
        var run = new ReviewRun(quick);

        if(_settings.RefusesOlderProgram(settingsPath, run))
            return run.ToResult(_clock.Now - started);

        var settings = _settings.Read(settingsPath);

        SettingsInTree.NoteSharedRules(settings, run);

        // the folder of the settings file is the repository's folder: a file's project is looked for no higher than there
        var repositoryFolder = Path.GetDirectoryName(Path.GetFullPath(settingsPath));

        // the paths alone are looked at first, so that no link is followed before a file in a folder left out is dropped
        var mayBeLeftOut = settings.ExcludeFolders.Count > 0 || NamesAPlaceToAskAbout(files, repositoryFolder) || IsReachedThroughALink(repositoryFolder);
        var answers = mayBeLeftOut ? null : FollowLinks(files, repositoryFolder);

        if(answers != null)
            mayBeLeftOut = PassThroughALink(answers);

        // git is asked only when a file may lie in a folder left out: nothing else of this review depends on the repository
        var repository = mayBeLeftOut && findRepository != null ? findRepository() : null;
        var exclusionFolder = repository == null ? repositoryFolder : repository.WorkFolder;
        var exclusions = mayBeLeftOut ? new FolderExclusions(exclusionFolder, settings.ExcludeFolders) : null;
        var excludedPaths = new HashSet<string>(LinkedFiles.PathComparer());
        var kept = files;

        // a file named in a folder left out is dropped before any link is followed, then those a link leads there from
        if(exclusions != null)
        {
            kept = OutsideExcludedFolders(kept, PlacesOf(kept, repository, exclusions), exclusions, excludedPaths);
            kept = OutsideExcludedFolders(kept, RealPlacesOf(PlacesOf(kept, repository, exclusions), exclusionFolder), exclusions, excludedPaths);
            answers = FollowLinks(kept, repositoryFolder);
        }

        var judged = FilesToJudge(kept, answers, repositoryFolder, run);

        // a file judged under its own path now has the path the link gave it, which may be spelled in a folder left out
        if(exclusions != null)
            judged = OutsideExcludedFolders(judged, PlacesOf(judged, repository, exclusions), exclusions, excludedPaths);

        if(excludedPaths.Count > 0)
            run.AddNote(ChangeSetReview.DescribeExcluded(excludedPaths.Count));

        foreach(var file in judged)
        {
            ReviewOne(file, settings.ActiveRules, run, repositoryFolder);
        }

        if(!quick)
            StructureReview.ReportUnsupported(settings.Structure, run);

        run.ApplyPolicies(settings.Strictness, activeRules: settings.ActiveRules);

        return run.ToResult(_clock.Now - started);
    }

    /// <summary>
    /// The files to judge, each once: a file behind a link that ends inside the folder of the settings file under its own
    /// path; a file behind a link that leads outside it, or whose end cannot be read, is said as not judged. A file named
    /// outside that folder is judged as it was named.
    /// </summary>
    private static List<FileToReview> FilesToJudge(IReadOnlyList<FileToReview> files, IReadOnlyList<LinkedPath> answers, string repositoryFolder, ReviewRun run)
    {
        var judged = new List<FileToReview>(files.Count);
        var judgedPaths = new HashSet<string>(LinkedFiles.PathComparer());
        var reachedThroughLink = new HashSet<string>(LinkedFiles.PathComparer());
        var leftOut = false;

        for(var i = 0; i < files.Count; i++)
        {
            var file = files[i];
            var answer = answers[i];

            if(answer.Kind == LinkKind.Outside || answer.Kind == LinkKind.Unknown)
            {
                run.AddCoverage(file.ReportedPath.Replace('\\', '/'), CoverageStatus.Failed, LinkedFiles.NotJudgedReason(answer, string.Empty));
                continue;
            }

            var toJudge = answer.Kind == LinkKind.Inside ? UnderItsOwnPath(file, answer, repositoryFolder) : file;
            var key = Path.GetFullPath(toJudge.ReadPath);
            var throughLink = answer.Kind == LinkKind.Inside;

            if(judgedPaths.Add(key))
            {
                judged.Add(toJudge);

                if(throughLink)
                    reachedThroughLink.Add(key);

                continue;
            }

            // the same file named twice, once through a link or not, is judged once
            if(throughLink || reachedThroughLink.Contains(key))
                leftOut = true;
        }

        if(leftOut)
            run.AddNote(LinkedFiles.JudgedOnceNote);

        return judged;
    }

    /// <summary>
    /// Whether the path of a file has a part named like a built-in folder, or lies outside the folder of the settings file: only
    /// the repository's top folder tells then whether the file is left out. Nothing on disk is looked at.
    /// </summary>
    private static bool NamesAPlaceToAskAbout(IReadOnlyList<FileToReview> files, string repositoryFolder)
    {
        foreach(var file in files)
        {
            var fullPath = Path.GetFullPath(file.ReadPath);

            if(FolderExclusions.NamesBuiltInFolder(FolderOf(fullPath)) || IsOutside(fullPath, repositoryFolder))
                return true;
        }

        return false;
    }

    // the top of a drive has no folder above it and stands for itself
    private static string FolderOf(string fullPath)
    {
        var folder = Path.GetDirectoryName(fullPath);

        return folder == null ? fullPath : folder;
    }

    private static bool IsOutside(string fullPath, string folder)
    {
        var relative = Path.GetRelativePath(folder, fullPath);

        return Path.IsPathRooted(relative) || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    // the links of the files are followed from the folder of the settings file down, which does not tell that the folder itself
    // lies behind one, such as a link to obj; the folder is looked at once, whatever the number of files
    private bool IsReachedThroughALink(string repositoryFolder)
    {
        return PassThroughALink(_fileSystem.FollowLinks(Path.GetPathRoot(repositoryFolder), new List<string> { repositoryFolder }));
    }

    // where a link leads is told from the top folder of the repository, so any link is a reason to ask for it
    private static bool PassThroughALink(IReadOnlyList<LinkedPath> answers)
    {
        foreach(var answer in answers)
        {
            if(answer.Kind != LinkKind.None)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The files whose place is not in a folder left out, in their order. The place of every other file is added to the
    /// excluded paths; nothing on disk is looked at.
    /// </summary>
    private static List<FileToReview> OutsideExcludedFolders(IReadOnlyList<FileToReview> files, IReadOnlyList<string> places, FolderExclusions exclusions, HashSet<string> excludedPaths)
    {
        var kept = new List<FileToReview>(files.Count);

        for(var i = 0; i < files.Count; i++)
        {
            // a folder outside the folder the exclusions are relative to is never left out
            if(exclusions.ExcludesFolder(FolderOf(places[i])))
            {
                excludedPaths.Add(places[i]);
            }
            else
            {
                kept.Add(files[i]);
            }
        }

        return kept;
    }

    /// <summary>
    /// The full path of each file. In a repository it is spelled from the top folder git names, so a file named from a folder
    /// reached through a link has the same place as the real one. A path already in a folder left out keeps its spelling: git
    /// names a current folder that is a link inside the repository by its target, which may not be left out.
    /// </summary>
    private static List<string> PlacesOf(IReadOnlyList<FileToReview> files, RepositoryLocation repository, FolderExclusions exclusions)
    {
        var places = new List<string>(files.Count);

        foreach(var file in files)
        {
            var fullPath = Path.GetFullPath(file.ReadPath);

            if(repository != null && !exclusions.ExcludesFolder(FolderOf(fullPath)))
                fullPath = Path.GetFullPath(repository.PathOf(fullPath), repository.WorkFolder);

            places.Add(fullPath);
        }

        return places;
    }

    // the places with every link that ends inside the folder replaced by its target; any other place stays as it is
    private List<string> RealPlacesOf(IReadOnlyList<string> places, string folder)
    {
        var answers = _fileSystem.FollowLinks(folder, places);
        var realPlaces = new List<string>(places.Count);

        for(var i = 0; i < places.Count; i++)
        {
            var isInside = answers[i].Kind == LinkKind.Inside;

            realPlaces.Add(isInside ? Path.GetFullPath(answers[i].RealPath, folder) : places[i]);
        }

        return realPlaces;
    }

    private IReadOnlyList<LinkedPath> FollowLinks(IReadOnlyList<FileToReview> files, string repositoryFolder)
    {
        var paths = new List<string>(files.Count);

        foreach(var file in files)
        {
            paths.Add(Path.GetFullPath(file.ReadPath));
        }

        // a path that does not lie below the folder is answered as passing through no link, and nothing of it is read
        return _fileSystem.FollowLinks(repositoryFolder, paths);
    }

    private static FileToReview UnderItsOwnPath(FileToReview file, LinkedPath answer, string repositoryFolder)
    {
        return new FileToReview(answer.RealPath, Path.Combine(repositoryFolder, answer.RealPath))
        {
            Change = file.Change,
            TextFromGit = file.TextFromGit
        };
    }

    private void ReviewOne(FileToReview file, IReadOnlyList<RuleDefinition> rules, ReviewRun run, string repositoryFolder)
    {
        try
        {
            _fileReviewer.Review(file, rules, run, repositoryFolder);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            run.AddCoverage(file.ReportedPath.Replace('\\', '/'), CoverageStatus.Failed, FailureText.Describe(exception));
        }
    }
}