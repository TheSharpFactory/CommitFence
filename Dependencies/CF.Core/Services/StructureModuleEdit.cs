using System;
using System.Collections.Generic;
using CF.Core.Rules;
using CF.Core.Structure;

namespace CF.Core.Services;

/// <summary>Adds, renames or removes a module under the settings lock.</summary>
internal sealed class StructureModuleEdit
{
    private readonly string _name;
    private readonly string _newName;

    public StructureModuleEdit(string name, string newName = null)
    {
        _name = name;
        _newName = newName;
    }

    public LayerDirections Add(List<ModuleDefinition> modules, LayerDirections directions)
    {
        CheckNewName(modules, _name);
        modules.Add(new ModuleDefinition(_name, Array.Empty<ModuleSelector>()));

        return directions;
    }

    public LayerDirections Rename(List<ModuleDefinition> modules, LayerDirections directions)
    {
        var index = FindModule(modules, _name);

        CheckNewName(modules, _newName);
        modules[index] = new ModuleDefinition(_newName, modules[index].Selectors);

        return WithPairs(directions, RenamePairs(directions.Allow, _name, _newName), RenamePairs(directions.Forbid, _name, _newName));
    }

    public LayerDirections Remove(List<ModuleDefinition> modules, LayerDirections directions)
    {
        modules.RemoveAt(FindModule(modules, _name));

        var allow = WithoutModule(directions.Allow, _name);

        if(directions.HasForbidList && directions.Allow.Count > 0 && allow.Count == 0 && modules.Count > 1)
            throw new RuleChangeException("Removing this module would remove the last allowed direction while both lists are present. Choose one direction list first.");

        return WithPairs(directions, allow, WithoutModule(directions.Forbid, _name));
    }

    public static int FindModule(List<ModuleDefinition> modules, string name)
    {
        var index = IndexOfModule(modules, name);

        if(index < 0)
            throw new RuleChangeException($"'{name}' is not a module.");

        return index;
    }

    private static int IndexOfModule(List<ModuleDefinition> modules, string name)
    {
        for(var i = 0; i < modules.Count; i++)
        {
            if(string.CompareOrdinal(modules[i].Name, name) == 0)
                return i;
        }

        return -1;
    }

    private static void CheckNewName(List<ModuleDefinition> modules, string name)
    {
        if(string.IsNullOrWhiteSpace(name) || string.CompareOrdinal(name, name.Trim()) != 0 || name.Contains("->", StringComparison.Ordinal))
            throw new RuleChangeException("Give the module a name without leading or trailing space or '->'.");

        if(IndexOfModule(modules, name) >= 0)
            throw new RuleChangeException($"A module named '{name}' already exists.");
    }

    public static LayerDirections WithPairs(LayerDirections current, IReadOnlyList<ModulePair> allow, IReadOnlyList<ModulePair> forbid)
    {
        return new LayerDirections(allow, forbid, current.HasAllowList, current.HasForbidList) { NoCycles = current.NoCycles };
    }

    private static List<ModulePair> RenamePairs(IReadOnlyList<ModulePair> pairs, string name, string newName)
    {
        var renamed = new List<ModulePair>();

        foreach(var pair in pairs)
        {
            var from = string.CompareOrdinal(pair.From, name) == 0 ? newName : pair.From;
            var to = string.CompareOrdinal(pair.To, name) == 0 ? newName : pair.To;

            renamed.Add(new ModulePair(from, to));
        }

        return renamed;
    }

    private static List<ModulePair> WithoutModule(IReadOnlyList<ModulePair> pairs, string name)
    {
        var remaining = new List<ModulePair>();

        foreach(var pair in pairs)
        {
            if(string.CompareOrdinal(pair.From, name) != 0 && string.CompareOrdinal(pair.To, name) != 0)
                remaining.Add(pair);
        }

        return remaining;
    }
}