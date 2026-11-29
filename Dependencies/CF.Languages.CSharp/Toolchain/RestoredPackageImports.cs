using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CF.Core.Ports;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// The files a restore writes for the projects of a plan, through which a package sets properties and items of a
/// project: read before the restore, so that afterwards the projects whose files changed can be told.
/// </summary>
/// <remarks>
/// A project is evaluated before its packages are restored, because the plan the restore follows comes from the
/// evaluation. In a tree that was never restored, or whose packages changed since, that evaluation saw the project
/// without what its packages set. The same text before and after the restore means it saw what the build sees.
/// </remarks>
internal sealed class RestoredPackageImports
{
    private readonly IFileSystem _fileSystem;
    private readonly List<ProjectUnit> _projects = new List<ProjectUnit>();
    private readonly List<string> _textsBefore = new List<string>();

    /// <summary>
    /// Reads the files of every project of the plan as they are now, once for a project with several frameworks.
    /// </summary>
    /// <param name="fileSystem">The files of the machine.</param>
    /// <param name="plan">The builds whose projects are about to be restored.</param>
    public RestoredPackageImports(IFileSystem fileSystem, BuildPlan plan)
    {
        var seen = new HashSet<string>(ToolchainPaths.Comparer);

        _fileSystem = fileSystem;

        foreach(var unit in plan.Order)
        {
            if(unit.PackageImportFiles == null || unit.PackageImportFiles.Count == 0 || !seen.Add(unit.Project.Path))
                continue;

            _projects.Add(unit);
            _textsBefore.Add(ReadTexts(unit.PackageImportFiles));
        }
    }

    /// <summary>
    /// Finds the projects with a file that is no longer what it was: written, rewritten or removed since.
    /// </summary>
    /// <returns>
    /// Those projects, in the order of the plan.
    /// </returns>
    public List<ProjectFile> FindChanged()
    {
        var changed = new List<ProjectFile>();

        for(var i = 0; i < _projects.Count; i++)
        {
            var unit = _projects[i];

            if(string.CompareOrdinal(_textsBefore[i], ReadTexts(unit.PackageImportFiles)) != 0)
                changed.Add(unit.Project);
        }

        return changed;
    }

    /// <summary>
    /// The texts of the files one after another, each closed by a character no such file holds, so that two sets of
    /// files are the same text only when every file is.
    /// </summary>
    private string ReadTexts(IReadOnlyList<string> files)
    {
        var texts = new StringBuilder();

        foreach(var file in files)
        {
            texts.Append(ReadText(file));
            texts.Append('\0');
        }

        return texts.ToString();
    }

    private string ReadText(string file)
    {
        try
        {
            if(!_fileSystem.FileExists(file))
                return string.Empty;

            return _fileSystem.ReadAllText(file);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // a file that cannot be read is taken as one that is not there
            return string.Empty;
        }
    }
}