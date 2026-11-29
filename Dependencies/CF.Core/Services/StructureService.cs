using System;
using System.Collections.Generic;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Structure;

namespace CF.Core.Services;

/// <inheritdoc cref="IStructureService" />
public sealed class StructureService : IStructureService
{
    private readonly ISettingsLock _settingsLock;
    private readonly SettingsFile _file;
    private readonly SettingsSaver _saver;
    private readonly IGit _git;
    private readonly IStructureJudgments _judgments;

    /// <summary>Creates the service over the settings and judgment stores.</summary>
    /// <param name="parts">The settings files, their lock, the languages, Git and the judgment store.</param>
    public StructureService(StructureServiceParts parts)
    {
        var reader = new SettingsReader(parts.Languages);

        _settingsLock = parts.SettingsLock;
        _file = new SettingsFile(parts.Files, reader);
        _saver = new SettingsSaver(parts.Files, reader);
        _git = parts.Git;
        _judgments = parts.Judgments;
    }

    /// <inheritdoc />
    public StructureReport Show(string folder)
    {
        var structure = _file.Read(SettingsFileName.PathIn(folder)).Structure;
        var pairs = AllowedPairs(structure);
        var modules = DescribeModules(structure.Modules, pairs);
        var directions = structure.Directions;
        var lists = new StructureDirectionLists(
            directions.HasAllowList ? DescribePairs(directions.Allow) : null,
            directions.HasForbidList ? DescribePairs(directions.Forbid) : null);
        var repository = _git.FindRepository(folder);

        return new StructureReport(modules, lists, pairs, repository == null ? null : _judgments.Read(repository));
    }

    private static List<StructureDirection> AllowedPairs(StructureRules structure)
    {
        var pairs = new List<StructureDirection>();

        foreach(var source in structure.Modules)
        {
            foreach(var target in structure.Modules)
            {
                if(string.CompareOrdinal(source.Name, target.Name) != 0 && structure.Directions.Permits(source.Name, target.Name))
                    pairs.Add(new StructureDirection(source.Name, target.Name));
            }
        }

        return pairs;
    }

    private static List<StructureDirection> DescribePairs(IReadOnlyList<ModulePair> pairs)
    {
        var directions = new List<StructureDirection>();

        foreach(var pair in pairs)
        {
            directions.Add(new StructureDirection(pair.From, pair.To));
        }

        return directions;
    }

    private static List<StructureModuleReport> DescribeModules(IReadOnlyList<ModuleDefinition> modules, List<StructureDirection> pairs)
    {
        var reports = new List<StructureModuleReport>();
        var bySource = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var byTarget = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach(var pair in pairs)
        {
            AddDirection(bySource, pair.From, pair.To);
            AddDirection(byTarget, pair.To, pair.From);
        }

        foreach(var module in modules)
        {
            var parts = new List<StructurePart>();

            foreach(var selector in module.Selectors)
            {
                parts.Add(new StructurePart(selector.Kind.ToString().ToLowerInvariant(), selector.Pattern));
            }

            reports.Add(new StructureModuleReport(module.Name, parts, DirectionsFor(bySource, module.Name), DirectionsFor(byTarget, module.Name)));
        }

        return reports;
    }

    private static void AddDirection(Dictionary<string, List<string>> directions, string module, string other)
    {
        if(!directions.TryGetValue(module, out var list))
        {
            list = new List<string>();
            directions.Add(module, list);
        }

        list.Add(other);
    }

    private static List<string> DirectionsFor(Dictionary<string, List<string>> directions, string name)
    {
        if(directions.TryGetValue(name, out var list))
            return list.GetRange(0, list.Count);

        return new List<string>();
    }

    /// <inheritdoc />
    public StructureChange AddModule(string folder, string name)
    {
        var edit = new StructureModuleEdit(name);

        return Edit(folder, $"Added module '{name}'.", edit.Add);
    }

    /// <inheritdoc />
    public StructureChange RenameModule(string folder, string name, string newName)
    {
        var edit = new StructureModuleEdit(name, newName);

        return Edit(folder, $"Renamed module '{name}' to '{newName}'.", edit.Rename);
    }

    /// <inheritdoc />
    public StructureChange RemoveModule(string folder, string name)
    {
        var edit = new StructureModuleEdit(name);

        return Edit(folder, $"Removed module '{name}'.", edit.Remove);
    }

    /// <inheritdoc />
    public StructureChange AddPart(string folder, string name, string part)
    {
        return EditPart(folder, name, part, true);
    }

    /// <inheritdoc />
    public StructureChange RemovePart(string folder, string name, string part)
    {
        return EditPart(folder, name, part, false);
    }

    /// <inheritdoc />
    public StructureChange SetDirection(string folder, string from, string to, bool allowed)
    {
        var message = allowed ? $"Allowed {from} to use {to}." : $"Stopped allowing {from} to use {to}.";
        var edit = new StructureDirectionEdit(from, to, allowed);
        var change = Edit(folder, message, edit.Apply);

        return edit.Initialized ? new StructureChange(change.Path, change.Before, change.After, message + " Every other use between modules is now a finding.") : change;
    }

    /// <inheritdoc />
    public void Undo(string folder, StructureChange change)
    {
        var path = SettingsFileName.PathIn(folder);

        using(var held = SettingsSaver.TakeLock(_settingsLock, path))
        {
            var text = _file.ReadText(path);

            if(string.CompareOrdinal(path, change.Path) != 0 || string.CompareOrdinal(text, change.After) != 0)
                throw new RuleChangeException("The settings file changed after this edit. Nothing was undone.");

            _saver.Restore(path, text, change.Before);
        }
    }

    private StructureChange EditPart(string folder, string name, string part, bool add)
    {
        var selector = StructureReader.ParseSelector(part);
        var message = add ? $"Added '{part}' to '{name}'." : $"Removed '{part}' from '{name}'.";
        var edit = new StructurePartEdit(name, part, selector, add);

        return Edit(folder, message, edit.Apply);
    }

    private StructureChange Edit(string folder, string message, Func<List<ModuleDefinition>, LayerDirections, LayerDirections> edit)
    {
        var path = SettingsFileName.PathIn(folder);

        using(var held = SettingsSaver.TakeLock(_settingsLock, path))
        {
            var text = _file.ReadText(path);
            var settings = _file.ParseAt(path, text);
            var structure = settings.Structure;
            var modules = new List<ModuleDefinition>();

            modules.AddRange(structure.Modules);

            var directions = edit(modules, structure.Directions);
            var updated = new StructureRules(modules, directions, structure.References, structure.Layout);
            var after = _saver.SaveStructure(path, text, settings.WithStructure(updated));

            return new StructureChange(path, text, after, message);
        }
    }
}