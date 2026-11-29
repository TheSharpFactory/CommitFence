using System;
using System.Collections.Generic;
using CF.Core.Changes;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Collects the seed units directly touched by changed files, and records source files not compiled by any unit.
/// </summary>
internal sealed class SeedCollector
{
    private readonly UnitGraph _graph;
    private readonly string _treeFolder;
    private readonly List<string> _notCovered;
    private readonly HashSet<string> _seenKeys = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<ProjectUnit> _seeds = new List<ProjectUnit>();

    public SeedCollector(UnitGraph graph, string treeFolder, List<string> notCovered)
    {
        _graph = graph;
        _treeFolder = treeFolder;
        _notCovered = notCovered;
    }

    public List<ProjectUnit> Collect(IReadOnlyList<ChangedFile> files)
    {
        foreach(var file in files)
        {
            AddFile(file);
            if(file.PreviousPath != null)
                AddFile(AsDeletedAtItsOldPlace(file));
        }

        return _seeds;
    }

    private void AddFile(ChangedFile file)
    {
        var fullPath = ToolchainPaths.Combine(_treeFolder, file.Path);

        if(ChangeSelector.IsSourceFile(file.Path))
        {
            AddSourceFile(file, fullPath);
        }
        else if(ChangeSelector.IsProjectFile(file.Path))
        {
            AddProjectFile(file, fullPath);
        }
        else if(ChangeSelector.IsImportableFile(file.Path))
        {
            AddAll(_graph.Units);
        }
        else if(ChangeSelector.IsBuildWideFile(file.Path))
        {
            var folder = ToolchainPaths.FolderOf(fullPath);

            foreach(var unit in _graph.Units)
            {
                if(ToolchainPaths.IsUnder(folder, unit.Project.Path))
                    AddUnit(unit);
            }
        }
        else
        {
            foreach(var unit in _graph.Units)
            {
                if(ToolchainPaths.IsUnder(ToolchainPaths.FolderOf(unit.Project.Path), fullPath))
                    AddUnit(unit);
            }
        }
    }

    private void AddProjectFile(ChangedFile file, string fullPath)
    {
        if(file.Status == ChangeStatus.Deleted || file.Status == ChangeStatus.Renamed)
        {
            AddAll(_graph.Units);
        }
        else
        {
            AddAll(_graph.UnitsOf(fullPath));
        }
    }

    private void AddSourceFile(ChangedFile file, string fullPath)
    {
        if(file.Status == ChangeStatus.Deleted)
        {
            var inside = new List<ProjectUnit>();

            foreach(var unit in _graph.Units)
            {
                if(ToolchainPaths.IsUnder(ToolchainPaths.FolderOf(unit.Project.Path), fullPath))
                    inside.Add(unit);
            }

            AddAll(inside.Count > 0 ? inside : _graph.Units);
            return;
        }

        var owners = new List<ProjectUnit>();

        foreach(var unit in _graph.Units)
        {
            if(unit.CompileFiles.Contains(fullPath))
                owners.Add(unit);
        }

        if(owners.Count == 0)
            _notCovered.Add(file.Path);

        AddAll(owners);
    }

    private void AddAll(IReadOnlyList<ProjectUnit> units)
    {
        foreach(var unit in units)
        {
            AddUnit(unit);
        }
    }

    private void AddUnit(ProjectUnit unit)
    {
        if(_seenKeys.Add(unit.Key))
            _seeds.Add(unit);
    }

    /// <summary>
    /// A renamed file left a place as well as reaching one: for the builds, the place it left is a deleted file.
    /// </summary>
    private static ChangedFile AsDeletedAtItsOldPlace(ChangedFile renamed)
    {
        return new ChangedFile
        {
            Path = renamed.PreviousPath,
            Language = renamed.Language,
            Status = ChangeStatus.Deleted,
            ChangedLines = new List<LineRange>()
        };
    }
}