using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Rules;

namespace CF.Analysis.Build;

/// <summary>
/// The projects a walk of a folder met, each read once, and the groups a reading of the whole folder judges its files in:
/// global usings apply to a whole compilation, so the files whose projects add the same ones are one group, judged in a
/// compilation of the whole folder with those usings, and no file gets a using its project does not give.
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
    /// The groups the reading of the whole folder judges its files in. When every project adds the same global usings, one
    /// group of all the files. When they differ, a using whose namespace or type exists nowhere in what is read is dropped
    /// first, and the files whose projects add the same ones are one group, the largest first (of two as large, the one with
    /// the ordinal first project folder). Each group's compilation reads every file of the folder, except a file of another
    /// group that declares, directly in the global namespace, the name an alias of the group gives: in its own build that
    /// file is not beside the alias, and beside it the name would resolve to neither.
    /// </summary>
    /// <param name="paths">The full path of each file of code, in ordinal order.</param>
    /// <param name="projectFolders">The project folder of each file that has one.</param>
    /// <param name="analysis">The analysis of all the files, not yet given any global using; asked for the names that exist only when the projects differ.</param>
    /// <param name="checks">What the files are judged by; it is told each file's own project, which its group does not tell.</param>
    /// <returns>The groups.</returns>
    public FolderReading Choose(IReadOnlyList<string> paths, Dictionary<string, string> projectFolders, ProjectAnalysis analysis, FolderChecks checks)
    {
        var contexts = new List<ProjectContext>(paths.Count);
        var folders = new List<string>(paths.Count);

        foreach(var path in paths)
        {
            projectFolders.TryGetValue(path, out var folder);

            var project = Of(folder);

            folders.Add(folder);
            contexts.Add(project);
            checks.TakeProject(path, project);
        }

        if(AllAlike(contexts))
            return new FolderReading(new FolderGroup[] { Whole(paths, folders, contexts) });

        return Grouped(paths, folders, contexts, new KnownNames(analysis.Declarations()));
    }

    private static FolderGroup Whole(IReadOnlyList<string> paths, List<string> folders, List<ProjectContext> contexts)
    {
        var group = new FolderGroup(contexts.Count == 0 ? Array.Empty<string>() : contexts[0].Directives);

        for(var i = 0; i < paths.Count; i++)
        {
            group.Add(paths[i], folders[i]);
        }

        group.ReadWith(paths);

        return group;
    }

    private static FolderReading Grouped(IReadOnlyList<string> paths, List<string> folders, List<ProjectContext> contexts, KnownNames names)
    {
        var kept = new Dictionary<ProjectContext, List<string>>();
        var groups = new Dictionary<string, FolderGroup>(StringComparer.Ordinal);
        var ordered = new List<FolderGroup>();

        for(var i = 0; i < paths.Count; i++)
        {
            var lines = KeptLines(contexts[i], names, kept);
            var key = KeyOf(lines);

            if(!groups.TryGetValue(key, out var group))
            {
                group = new FolderGroup(lines);
                groups.Add(key, group);
                ordered.Add(group);
            }

            group.Add(paths[i], folders[i]);
        }

        ordered.Sort(FolderGroup.LargerFirst);

        foreach(var group in ordered)
        {
            group.ReadWith(SourcesOf(group, paths, names));
        }

        return new FolderReading(ordered);
    }

    // every file of the folder but those of other groups that declare in the global namespace a name an alias of the group gives
    private static IReadOnlyList<string> SourcesOf(FolderGroup group, IReadOnlyList<string> paths, KnownNames names)
    {
        var comparer = FilePaths.Comparer();
        var own = new HashSet<string>(group.Files, comparer);
        var clashing = new HashSet<string>(comparer);

        foreach(var line in group.Lines)
        {
            var alias = UsingItem.AliasOf(line);

            if(alias == null)
                continue;

            foreach(var file in names.FilesDeclaring(alias))
            {
                if(!own.Contains(file))
                    clashing.Add(file);
            }
        }

        if(clashing.Count == 0)
            return paths;

        var sources = new List<string>(paths.Count);

        foreach(var path in paths)
        {
            if(!clashing.Contains(path))
                sources.Add(path);
        }

        return sources;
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