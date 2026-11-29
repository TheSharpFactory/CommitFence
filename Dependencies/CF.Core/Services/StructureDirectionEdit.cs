using System;
using System.Collections.Generic;
using CF.Core.Rules;
using CF.Core.Structure;

namespace CF.Core.Services;

/// <summary>Sets one direction between modules and tracks whether it initializes the allow list.</summary>
internal sealed class StructureDirectionEdit
{
    private readonly string _from;
    private readonly string _to;
    private readonly bool _allowed;

    public StructureDirectionEdit(string from, string to, bool allowed)
    {
        _from = from;
        _to = to;
        _allowed = allowed;
    }

    public bool Initialized { get; private set; }

    public LayerDirections Apply(List<ModuleDefinition> modules, LayerDirections directions)
    {
        StructureModuleEdit.FindModule(modules, _from);
        StructureModuleEdit.FindModule(modules, _to);

        if(string.CompareOrdinal(_from, _to) == 0)
            throw new RuleChangeException("A module may always use itself.");

        if(_allowed && !directions.HasAllowList && !directions.HasForbidList)
        {
            Initialized = true;
            return new LayerDirections(new ModulePair[] { new ModulePair(_from, _to) }, Array.Empty<ModulePair>(), true, false) { NoCycles = directions.NoCycles };
        }

        if(directions.HasAllowList == directions.HasForbidList)
            throw new RuleChangeException("Set exactly one direction list, 'allow' or 'forbid', in the settings file before editing directions.");

        if(directions.Permits(_from, _to) == _allowed)
            throw new RuleChangeException(_allowed ? $"{_from} may already use {_to}." : $"{_from} may not use {_to}.");

        return directions.HasAllowList
            ? StructureModuleEdit.WithPairs(directions, ChangePair(directions.Allow, _allowed), directions.Forbid)
            : StructureModuleEdit.WithPairs(directions, directions.Allow, ChangePair(directions.Forbid, !_allowed));
    }

    private List<ModulePair> ChangePair(IReadOnlyList<ModulePair> pairs, bool add)
    {
        var updated = new List<ModulePair>();

        foreach(var pair in pairs)
        {
            if(!pair.Is(_from, _to))
                updated.Add(pair);
        }

        if(add)
            updated.Add(new ModulePair(_from, _to));

        return updated;
    }
}