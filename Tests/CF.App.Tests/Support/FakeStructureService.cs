using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Services;
using CF.Core.Texts;

namespace CF.App.Tests.Support;

/// <summary>A structure report and reversible edits for exercising the desktop's translation of the service.</summary>
internal sealed class FakeStructureService : IStructureService
{
    private readonly Dictionary<StructureChange, StructureReport> _before = new Dictionary<StructureChange, StructureReport>();

    public StructureReport Report { get; set; } = Build(Array.Empty<StructureModuleReport>(), Array.Empty<StructureDirection>());

    public List<string> Calls { get; } = new List<string>();

    public bool RefuseWrite { get; set; }

    public StructureReport Show(string folder)
    {
        return Report;
    }

    public StructureChange AddModule(string folder, string name)
    {
        var modules = new List<StructureModuleReport>(Report.Modules);

        modules.Add(new StructureModuleReport(name, Array.Empty<StructurePart>(), Array.Empty<string>(), Array.Empty<string>()));

        return Save("add " + name, modules, Report.AllowedDirections);
    }

    public StructureChange RenameModule(string folder, string name, string newName)
    {
        var modules = new List<StructureModuleReport>();

        foreach(var module in Report.Modules)
        {
            if(module.Name == name)
            {
                modules.Add(module with { Name = newName });
            }
            else
            {
                modules.Add(module);
            }
        }

        var directions = new List<StructureDirection>();

        foreach(var edge in Report.AllowedDirections)
        {
            directions.Add(new StructureDirection(edge.From == name ? newName : edge.From, edge.To == name ? newName : edge.To));
        }

        return Save("rename " + name, modules, directions);
    }

    public StructureChange RemoveModule(string folder, string name)
    {
        var modules = new List<StructureModuleReport>();

        foreach(var module in Report.Modules)
        {
            if(module.Name != name)
                modules.Add(module);
        }

        var directions = new List<StructureDirection>();

        foreach(var edge in Report.AllowedDirections)
        {
            if(edge.From != name && edge.To != name)
                directions.Add(edge);
        }

        return Save("remove " + name, modules, directions);
    }

    public StructureChange AddPart(string folder, string name, string part)
    {
        var remaining = part.AsSpan();
        var kind = TextPieces.TakeNext(ref remaining, ':').ToString();
        var pattern = remaining.ToString();
        var module = ModuleNamed(name);
        var parts = new List<StructurePart>();

        if(module != null)
            parts.AddRange(module.Parts);

        parts.Add(new StructurePart(kind, pattern));

        return SaveParts("add " + part, name, parts);
    }

    public StructureChange RemovePart(string folder, string name, string part)
    {
        var module = ModuleNamed(name);
        var parts = new List<StructurePart>();

        if(module != null)
        {
            foreach(var item in module.Parts)
            {
                if(item.ToString() != part)
                    parts.Add(item);
            }
        }

        return SaveParts("remove " + part, name, parts);
    }

    public StructureChange SetDirection(string folder, string from, string to, bool allowed)
    {
        var edge = new StructureDirection(from, to);
        var directions = new List<StructureDirection>();

        if(allowed)
        {
            directions.AddRange(Report.AllowedDirections);
            directions.Add(edge);
        }
        else
        {
            foreach(var item in Report.AllowedDirections)
            {
                if(item != edge)
                    directions.Add(item);
            }
        }

        return Save((allowed ? "allow " : "stop allowing ") + edge, Report.Modules, directions);
    }

    public void Undo(string folder, StructureChange change)
    {
        Calls.Add("undo " + change.Message);
        Report = _before[change];
    }

    private StructureModuleReport ModuleNamed(string name)
    {
        foreach(var module in Report.Modules)
        {
            if(module.Name == name)
                return module;
        }

        return null;
    }

    private StructureChange SaveParts(string action, string name, IReadOnlyList<StructurePart> parts)
    {
        var modules = new List<StructureModuleReport>();

        foreach(var module in Report.Modules)
        {
            if(module.Name == name)
            {
                modules.Add(module with { Parts = parts });
            }
            else
            {
                modules.Add(module);
            }
        }

        return Save(action, modules, Report.AllowedDirections);
    }

    private StructureChange Save(string action, IEnumerable<StructureModuleReport> modules, IEnumerable<StructureDirection> directions)
    {
        Calls.Add(action);

        if(RefuseWrite)
            throw new RuleChangeException("The settings file could not be written, and it is unchanged: Access denied.");

        var change = new StructureChange("commitfence.json", string.Empty, string.Empty, action);

        _before.Add(change, Report);
        Report = Build(modules, directions, Report.LastJudgment);

        return change;
    }

    public static StructureReport Build(IEnumerable<StructureModuleReport> modules, IEnumerable<StructureDirection> directions, StructureJudgment judgment = null)
    {
        var pairs = directions.Distinct().ToList();
        var outgoing = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var incoming = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach(var edge in pairs)
        {
            Remember(outgoing, edge.From, edge.To);
            Remember(incoming, edge.To, edge.From);
        }

        var reports = new List<StructureModuleReport>();

        foreach(var module in modules)
        {
            reports.Add(module with
            {
                MayUse = NamesOf(outgoing, module.Name),
                UsedBy = NamesOf(incoming, module.Name)
            });
        }

        return new StructureReport(reports, new StructureDirectionLists(pairs, null), pairs, judgment);
    }

    private static void Remember(Dictionary<string, List<string>> namesByModule, string module, string name)
    {
        if(!namesByModule.TryGetValue(module, out var names))
        {
            names = new List<string>();
            namesByModule[module] = names;
        }

        names.Add(name);
    }

    private static List<string> NamesOf(Dictionary<string, List<string>> namesByModule, string module)
    {
        if(namesByModule.TryGetValue(module, out var names))
            return names.ToList();

        return new List<string>();
    }
}