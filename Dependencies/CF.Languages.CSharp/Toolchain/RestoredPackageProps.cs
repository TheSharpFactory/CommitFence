using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// The files a restore writes for the projects of a plan, through which a package sets properties and items of a
/// project: read before the restore, so that afterwards the projects whose file changed can be told.
/// </summary>
/// <remarks>
/// A project is evaluated before its packages are restored, because the plan the restore follows comes from the
/// evaluation. In a tree that was never restored, or whose packages changed since, that evaluation saw the project
/// without what its packages set. The same text before and after the restore means it saw what the build sees.
/// </remarks>
internal sealed class RestoredPackageProps
{
    private readonly IFileSystem _fileSystem;
    private readonly List<ProjectUnit> _projects = new List<ProjectUnit>();
    private readonly List<string> _textsBefore = new List<string>();

    /// <summary>
    /// Reads the file of every project of the plan as it is now, once for a project with several frameworks.
    /// </summary>
    /// <param name="fileSystem">The files of the machine.</param>
    /// <param name="plan">The builds whose projects are about to be restored.</param>
    public RestoredPackageProps(IFileSystem fileSystem, BuildPlan plan)
    {
        var seen = new HashSet<string>(ToolchainPaths.Comparer);

        _fileSystem = fileSystem;

        foreach(var unit in plan.Order)
        {
            if(string.IsNullOrEmpty(unit.PackagePropsFile) || !seen.Add(unit.Project.Path))
                continue;

            _projects.Add(unit);
            _textsBefore.Add(ReadText(unit.PackagePropsFile));
        }
    }

    /// <summary>
    /// Finds the projects whose file is no longer what it was: written, rewritten or removed since.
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

            if(string.CompareOrdinal(_textsBefore[i], ReadText(unit.PackagePropsFile)) != 0)
                changed.Add(unit.Project);
        }

        return changed;
    }

    private string ReadText(string file)
    {
        try
        {
            if(!_fileSystem.FileExists(file))
                return null;

            return _fileSystem.ReadAllText(file);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // a file that cannot be read is taken as one that is not there
            return null;
        }
    }
}