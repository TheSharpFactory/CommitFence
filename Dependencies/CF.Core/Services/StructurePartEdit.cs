using System.Collections.Generic;
using CF.Core.Rules;
using CF.Core.Structure;

namespace CF.Core.Services;

/// <summary>Adds or removes a selector under the settings lock.</summary>
internal sealed class StructurePartEdit
{
    private readonly string _name;
    private readonly string _part;
    private readonly ModuleSelector _selector;
    private readonly bool _add;

    public StructurePartEdit(string name, string part, ModuleSelector selector, bool add)
    {
        _name = name;
        _part = part;
        _selector = selector;
        _add = add;
    }

    public LayerDirections Apply(List<ModuleDefinition> modules, LayerDirections directions)
    {
        var index = StructureModuleEdit.FindModule(modules, _name);
        var parts = new List<ModuleSelector>();

        parts.AddRange(modules[index].Selectors);

        var matching = IndexOfPart(parts);

        if(_add == (matching >= 0))
            throw new RuleChangeException(_add ? $"'{_name}' already has the part '{_part}'." : $"'{_name}' does not have the part '{_part}'.");

        if(_add)
        {
            parts.Add(_selector);
        }
        else
        {
            parts.RemoveAt(matching);
        }

        modules[index] = new ModuleDefinition(_name, parts);

        return directions;
    }

    private int IndexOfPart(List<ModuleSelector> parts)
    {
        for(var i = 0; i < parts.Count; i++)
        {
            var part = parts[i];

            if(part.Kind == _selector.Kind && string.CompareOrdinal(part.Pattern, _selector.Pattern) == 0)
                return i;
        }

        return -1;
    }
}