using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Rules;

namespace CF.Analysis.Build;

/// <summary>
/// The projects a walk of a folder met, each read once, and the choice of the files a reading of the whole folder takes in:
/// one compilation cannot give two projects different global usings, so only files whose projects add the same ones are read
/// together, and no file gets a using its project does not give.
/// </summary>
/// <remarks>
/// A project inside the folder is read from its project files and the nearest Directory.Build.props and
/// Directory.Build.targets the walk met at or above it; one the walk did not meet is taken from the files the caller read
/// at or above the folder. Nothing above the folder is opened.
/// </remarks>
internal sealed class FolderProjects
{
    private static readonly ProjectContext _none = new ProjectContext(null, null, null, null);

    private readonly StringComparer _comparer = FilePaths.Comparer();
    private readonly string _root;
    private readonly SourceFiles _met;
    private readonly ProjectContext _outer;
    private readonly string _outerFolder;
    private readonly IReadOnlyList<ProjectFileText> _above;
    private readonly Dictionary<string, ProjectContext> _read;
    private readonly BuildNotes _notes = new BuildNotes();

    /// <summary>
    /// Starts the projects of a walked folder.
    /// </summary>
    /// <param name="folder">The folder that was walked.</param>
    /// <param name="met">What the walk met.</param>
    /// <param name="outer">The project of the folder itself, as the caller read it; null when nothing is known.</param>
    /// <param name="above">The nearest Directory.Build.props and Directory.Build.targets at or above the folder, as the caller read them; null for none.</param>
    public FolderProjects(string folder, SourceFiles met, ProjectContext outer, IReadOnlyList<ProjectFileText> above)
    {
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        _met = met;
        _outer = outer;
        _outerFolder = outer == null || outer.Folder == null ? null : Path.TrimEndingDirectorySeparator(Path.GetFullPath(outer.Folder));
        _read = new Dictionary<string, ProjectContext>(_comparer);
        _above = above == null ? Array.Empty<ProjectFileText>() : above;
    }

    /// <summary>What could not be told of the projects read here, each once; the project of the folder itself is not among them.</summary>
    public IReadOnlyList<ProjectNote> Notes
    {
        get { return _notes.All; }
    }

    /// <summary>
    /// The files the reading of the whole folder takes in. When every project adds the same global usings, all of them; when
    /// they differ, a using whose namespace or type exists nowhere in what is read is dropped first, and the largest group of
    /// files whose projects add the same ones is taken (of two as large, the one with the ordinal first project folder).
    /// </summary>
    /// <param name="paths">The full path of each file of code, in ordinal order.</param>
    /// <param name="projectFolders">The project folder of each file that has one.</param>
    /// <param name="analysis">The analysis of all the files, not yet given any global using; asked for the names that exist only when the projects differ.</param>
    /// <returns>The files read together and their global usings.</returns>
    public FolderReading Choose(IReadOnlyList<string> paths, Dictionary<string, string> projectFolders, ProjectAnalysis analysis)
    {
        var contexts = new List<ProjectContext>(paths.Count);
        var folders = new List<string>(paths.Count);

        foreach(var path in paths)
        {
            projectFolders.TryGetValue(path, out var folder);
            folders.Add(folder);
            contexts.Add(Of(folder));
        }

        if(AllAlike(contexts))
            return new FolderReading(paths, contexts.Count == 0 ? Array.Empty<string>() : contexts[0].Directives);

        return Largest(paths, folders, contexts, new KnownNames(analysis.Declarations()));
    }

    private static FolderReading Largest(IReadOnlyList<string> paths, List<string> folders, List<ProjectContext> contexts, KnownNames names)
    {
        var kept = new Dictionary<ProjectContext, List<string>>();
        var groups = new Dictionary<string, FolderGroup>(StringComparer.Ordinal);
        var largest = (FolderGroup)null;

        for(var i = 0; i < paths.Count; i++)
        {
            var lines = KeptLines(contexts[i], names, kept);
            var key = KeyOf(lines);

            if(!groups.TryGetValue(key, out var group))
            {
                group = new FolderGroup(lines);
                groups.Add(key, group);
            }

            group.Add(paths[i], folders[i]);
        }

        foreach(var group in groups.Values)
        {
            if(largest == null || group.IsLargerThan(largest))
                largest = group;
        }

        return new FolderReading(largest.Files, largest.Lines);
    }

    private static List<string> KeptLines(ProjectContext context, KnownNames names, Dictionary<ProjectContext, List<string>> kept)
    {
        if(kept.TryGetValue(context, out var known))
            return known;

        var lines = new List<string>(context.Directives.Count);

        foreach(var line in context.Directives)
        {
            if(names.Has(line))
                lines.Add(line);
        }

        kept.Add(context, lines);

        return lines;
    }

    private static bool AllAlike(List<ProjectContext> contexts)
    {
        if(contexts.Count == 0)
            return true;

        var first = KeyOf(contexts[0].Directives);

        for(var i = 1; i < contexts.Count; i++)
        {
            if(!ReferenceEquals(contexts[i], contexts[0]) && string.CompareOrdinal(KeyOf(contexts[i].Directives), first) != 0)
                return false;
        }

        return true;
    }

    // the lines in ordinal order, so that the same usings in another order are the same set
    private static string KeyOf(IReadOnlyList<string> lines)
    {
        var sorted = new List<string>(lines);

        sorted.Sort(StringComparer.Ordinal);

        return string.Join("\n", sorted);
    }

    /// <summary>
    /// The project of a project folder: the caller's for the folder itself, none for code with no project, otherwise read
    /// once from what the walk met.
    /// </summary>
    /// <param name="projectFolder">The full path of the project folder; null for code with no project.</param>
    /// <returns>The project.</returns>
    public ProjectContext Of(string projectFolder)
    {
        if(projectFolder == null)
            return _none;

        if(_outerFolder != null && _comparer.Equals(projectFolder, _outerFolder))
            return _outer;

        if(_read.TryGetValue(projectFolder, out var known))
            return known;

        var project = BuildUsings.Read(projectFolder, TextsOf(projectFolder));

        _notes.AddAll(project.Notes);
        _read.Add(projectFolder, project);

        return project;
    }

    private List<ProjectFileText> TextsOf(string projectFolder)
    {
        var texts = new List<ProjectFileText>();

        foreach(var project in _met.Projects)
        {
            if(_comparer.Equals(Path.GetDirectoryName(project), projectFolder))
                AddText(project, texts);
        }

        AddShared(projectFolder, BuildFileRole.Props, texts);
        AddShared(projectFolder, BuildFileRole.Targets, texts);

        return texts;
    }

    // the nearest file of the role at or above the project folder inside the walk, otherwise the one the caller read at or
    // above the folder
    private void AddShared(string projectFolder, BuildFileRole role, List<ProjectFileText> texts)
    {
        var folder = projectFolder;

        while(folder != null)
        {
            foreach(var shared in _met.SharedBuildFiles)
            {
                if(BuildFileNames.RoleOf(shared) == role && _comparer.Equals(Path.GetDirectoryName(shared), folder))
                {
                    AddText(shared, texts);
                    return;
                }
            }

            if(_comparer.Equals(folder, _root))
                break;

            folder = Path.GetDirectoryName(folder);
        }

        foreach(var text in _above)
        {
            if(BuildFileNames.RoleOf(text.Path) == role)
            {
                texts.Add(text);
                return;
            }
        }
    }

    // a file that cannot be read adds nothing
    private static void AddText(string path, List<ProjectFileText> texts)
    {
        try
        {
            texts.Add(new ProjectFileText(path, File.ReadAllText(path)));
        }
        catch(IOException)
        {
            // left out
        }
        catch(UnauthorizedAccessException)
        {
            // left out
        }
    }
}