using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// Finds the folder of the project a file belongs to, the nearest folder, from the file's own folder up to the repository's
/// folder, that holds a project file of the language, and reads the files that say how that project is built. One instance
/// serves one review and one store, so each folder is listed at most once.
/// </summary>
/// <remarks>
/// It looks at the folders between a file and the repository's folder, the repository's included, and at nothing above the
/// repository's folder.
/// </remarks>
internal sealed class ProjectFolders
{
    private readonly IProjectFileStore _store;
    private readonly IToolchain _toolchain;
    private readonly Dictionary<string, IReadOnlyList<string>> _listings;

    public ProjectFolders(IProjectFileStore store, IToolchain toolchain)
    {
        _store = store;
        _toolchain = toolchain;
        _listings = new Dictionary<string, IReadOnlyList<string>>(PathComparer());
    }

    /// <summary>
    /// The folder of the file's project.
    /// </summary>
    /// <param name="repositoryFolder">The full path of the repository's folder, which the search never goes above.</param>
    /// <param name="file">The full path of the file.</param>
    /// <returns>The full path of the nearest folder with a project file; null when there is none, and when the file is not under the repository's folder.</returns>
    public string Find(string repositoryFolder, string file)
    {
        if(_toolchain == null)
            return null;

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(repositoryFolder));
        var folder = Path.GetDirectoryName(Path.GetFullPath(file));

        return Search(root, folder);
    }

    /// <summary>
    /// The folder of the project a folder belongs to.
    /// </summary>
    /// <param name="repositoryFolder">The full path of the repository's folder, which the search never goes above.</param>
    /// <param name="folder">The full path of the folder, which is looked at first.</param>
    /// <returns>The full path of the nearest folder with a project file, the folder itself and the repository's folder included; null when there is none, and when the folder is not at or under the repository's folder.</returns>
    public string FindForFolder(string repositoryFolder, string folder)
    {
        if(_toolchain == null)
            return null;

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(repositoryFolder));
        var start = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

        return Search(root, start);
    }

    /// <summary>
    /// The texts of the files that say how a project is built: the project files in its folder, and the nearest file of each
    /// name at or above the folder, up to the repository's folder, that the build of every project below it reads.
    /// </summary>
    /// <param name="repositoryFolder">The full path of the repository's folder, which the search never goes above.</param>
    /// <param name="projectFolder">The full path of the project's folder; null when the code has no project.</param>
    /// <param name="codeFolder">The full path of the folder of the code, where the search starts when there is no project.</param>
    /// <returns>The texts, the project files first, each in ordinal order of its path; a file that cannot be read is left out.</returns>
    public IReadOnlyList<ProjectFileText> TextsOf(string repositoryFolder, string projectFolder, string codeFolder)
    {
        var texts = new List<ProjectFileText>();

        if(_toolchain == null)
            return texts;

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(repositoryFolder));
        var start = Path.TrimEndingDirectorySeparator(Path.GetFullPath(projectFolder == null ? codeFolder : projectFolder));

        if(projectFolder != null)
            AddProjectFiles(start, texts);

        if(IsAtOrUnder(start, root))
            AddNearestSharedFiles(root, start, texts);

        return texts;
    }

    private void AddProjectFiles(string folder, List<ProjectFileText> texts)
    {
        foreach(var path in ListingOf(folder))
        {
            if(_toolchain.IsProjectFile(path))
                AddText(path, texts);
        }
    }

    // MSBuild takes the nearest file of each name, and nothing above it
    private void AddNearestSharedFiles(string root, string start, List<ProjectFileText> texts)
    {
        var found = new HashSet<string>(PathComparer());
        var folder = start;

        while(folder != null)
        {
            foreach(var path in ListingOf(folder))
            {
                if(_toolchain.IsSharedBuildFile(path) && found.Add(Path.GetFileName(path)))
                    AddText(path, texts);
            }

            if(string.Equals(folder, root, Comparison()))
                return;

            folder = Path.GetDirectoryName(folder);
        }
    }

    private void AddText(string path, List<ProjectFileText> texts)
    {
        var text = _store.ReadText(path);

        if(text != null)
            texts.Add(new ProjectFileText(path, text));
    }

    private string Search(string root, string folder)
    {
        if(folder == null || !IsAtOrUnder(folder, root))
            return null;

        while(folder != null)
        {
            if(HoldsProjectFile(folder))
                return folder;

            if(string.Equals(folder, root, Comparison()))
                return null;

            folder = Path.GetDirectoryName(folder);
        }

        return null;
    }

    private static bool IsAtOrUnder(string folder, string root)
    {
        if(string.Equals(folder, root, Comparison()))
            return true;

        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;

        return folder.StartsWith(prefix, Comparison());
    }

    private bool HoldsProjectFile(string folder)
    {
        foreach(var path in ListingOf(folder))
        {
            if(_toolchain.IsProjectFile(path))
                return true;
        }

        return false;
    }

    private IReadOnlyList<string> ListingOf(string folder)
    {
        if(_listings.TryGetValue(folder, out var known))
            return known;

        var files = new List<string>(_store.FilesIn(folder));

        files.Sort(StringComparer.Ordinal);
        _listings.Add(folder, files);

        return files;
    }

    /// <summary>
    /// Compares paths without regard to case where the file system does not tell them apart (Windows).
    /// </summary>
    /// <returns>The comparer of paths on this machine.</returns>
    public static StringComparer PathComparer()
    {
        return StringComparer.FromComparison(Comparison());
    }

    // paths are compared without regard to case where the file system does not tell them apart (Windows)
    private static StringComparison Comparison()
    {
        if(OperatingSystem.IsWindows())
            return StringComparison.OrdinalIgnoreCase;

        return StringComparison.Ordinal;
    }
}