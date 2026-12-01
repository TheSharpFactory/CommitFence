using System;
using System.Collections.Generic;
using System.IO;

namespace CF.Analysis;

/// <summary>
/// Tells, for each C# file met by a walk of a folder, the folder of its project: the nearest folder at or above the file, and
/// not above the folder that was walked, that holds a project file; a file with none there gets the project folder the caller
/// gave for the folder itself. It works from the paths the walk met and looks at no disk.
/// </summary>
internal sealed class ProjectFolderMap
{
    private readonly StringComparer _comparer = FilePaths.Comparer();
    private readonly string _root;
    private readonly string _outerProjectFolder;
    private readonly HashSet<string> _holders;
    private readonly Dictionary<string, string> _known;

    /// <summary>
    /// Starts the map for a walked folder.
    /// </summary>
    /// <param name="folder">The folder that was walked.</param>
    /// <param name="projectFiles">The full paths of the project files the walk met.</param>
    /// <param name="outerProjectFolder">The folder that holds the project file of the walked folder itself, as the caller found it; null when it is not known. It is not checked against the disk.</param>
    public ProjectFolderMap(string folder, IReadOnlyList<string> projectFiles, string outerProjectFolder)
    {
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        _outerProjectFolder = outerProjectFolder == null ? null : Path.TrimEndingDirectorySeparator(Path.GetFullPath(outerProjectFolder));
        _holders = new HashSet<string>(_comparer);
        _known = new Dictionary<string, string>(_comparer);

        foreach(var project in projectFiles)
        {
            _holders.Add(Path.GetDirectoryName(project));
        }
    }

    /// <summary>
    /// The project folder of each file that has one.
    /// </summary>
    /// <param name="codeFiles">The full paths of the C# files the walk met.</param>
    /// <returns>The full path of the project folder of each file, keyed by the file's path; a file with no project is not in it.</returns>
    public Dictionary<string, string> Of(IReadOnlyList<string> codeFiles)
    {
        var map = new Dictionary<string, string>(_comparer);

        foreach(var path in codeFiles)
        {
            var projectFolder = ProjectFolderAt(Path.GetDirectoryName(path));

            if(projectFolder != null)
                map.Add(path, projectFolder);
        }

        return map;
    }

    private string ProjectFolderAt(string folder)
    {
        if(folder == null)
            return null;

        if(_known.TryGetValue(folder, out var found))
            return found;

        var projectFolder = (string)null;

        if(_holders.Contains(folder))
        {
            projectFolder = folder;
        }
        else if(!_comparer.Equals(folder, _root))
        {
            projectFolder = ProjectFolderAt(Path.GetDirectoryName(folder));
        }
        else
        {
            projectFolder = _outerProjectFolder;
        }

        _known.Add(folder, projectFolder);

        return projectFolder;
    }
}