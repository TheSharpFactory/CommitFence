using System;
using System.Collections.Generic;
using System.Text.Json;
using CF.Core.Structure;

namespace CF.Core.Rules.Settings;

/// <summary>
/// Reads the modules and their directions and preserves rules that the review cannot yet judge.
/// </summary>
internal sealed class StructureReader
{
    private readonly JsonPositions _positions;

    private static string DirectionSeparator { get; } = "->";

    public StructureReader(JsonPositions positions)
    {
        _positions = positions;
    }

    public StructureRules Read(StructureDto dto, string path)
    {
        if(dto == null)
            return StructureRules.None;

        RejectUnknownKeys(dto.UnknownKeys, path, "the structure part");

        var modules = ReadModules(dto.Modules, JsonPositions.Join(path, "modules"));
        var directionsDto = dto.Directions;
        var directions = ReadDirections(directionsDto == null ? new DirectionsDto() : directionsDto, modules, JsonPositions.Join(path, "directions"));

        CheckRuleObjects(dto.References, JsonPositions.Join(path, "references"));
        CheckRuleObjects(dto.Layout, JsonPositions.Join(path, "layout"));

        return new StructureRules(modules, directions, dto.References, dto.Layout);
    }

    private void RejectUnknownKeys(Dictionary<string, JsonElement> unknownKeys, string path, string where)
    {
        if(unknownKeys == null)
            return;

        foreach(var key in unknownKeys.Keys)
        {
            throw _positions.ErrorAt(JsonPositions.Join(path, key), $"The key '{key}' is not known in {where}.");
        }
    }

    private void CheckRuleObjects(List<JsonElement> rules, string path)
    {
        if(rules == null)
            return;

        for(var i = 0; i < rules.Count; i++)
        {
            if(rules[i].ValueKind != JsonValueKind.Object)
                throw _positions.ErrorAt(path + "[" + i + "]", "A structure rule must be a JSON object.");
        }
    }

    private List<ModuleDefinition> ReadModules(Dictionary<string, List<string>> entries, string path)
    {
        var modules = new List<ModuleDefinition>();

        if(entries == null)
            return modules;

        foreach(var entry in entries)
        {
            modules.Add(ReadModule(entry.Key, entry.Value, JsonPositions.Join(path, entry.Key)));
        }

        return modules;
    }

    private ModuleDefinition ReadModule(string name, List<string> texts, string path)
    {
        if(string.IsNullOrWhiteSpace(name))
            throw _positions.ErrorAt(path, "A module needs a name.");

        var selectors = new List<ModuleSelector>();

        if(texts != null)
        {
            for(var i = 0; i < texts.Count; i++)
            {
                selectors.Add(ReadSelector(texts[i], path + "[" + i + "]"));
            }
        }

        return new ModuleDefinition(name, selectors);
    }

    private ModuleSelector ReadSelector(string text, string path)
    {
        try
        {
            return ParseSelector(text == null ? string.Empty : text);
        }
        catch(RuleChangeException exception)
        {
            throw _positions.ErrorAt(path, exception.Message);
        }
    }

    public static ModuleSelector ParseSelector(string text)
    {
        var selector = text.AsSpan();
        var colon = selector.IndexOf(':');

        if(colon <= 0 || colon == selector.Length - 1)
            throw new RuleChangeException("A selector is written kind:pattern, with the kind namespace, project or folder, such as namespace:*.Domain.");

        var kind = ParseSelectorKind(selector.Slice(0, colon));
        var pattern = selector.Slice(colon + 1).ToString();

        return new ModuleSelector(kind, pattern);
    }

    private static ModuleSelectorKind ParseSelectorKind(ReadOnlySpan<char> kind)
    {
        if(kind.Equals("namespace", StringComparison.Ordinal))
            return ModuleSelectorKind.Namespace;

        if(kind.Equals("project", StringComparison.Ordinal))
            return ModuleSelectorKind.Project;

        if(kind.Equals("folder", StringComparison.Ordinal))
            return ModuleSelectorKind.Folder;

        throw new RuleChangeException($"'{kind.ToString()}' is not a kind of selector. Use namespace, project or folder.");
    }

    private LayerDirections ReadDirections(DirectionsDto dto, IReadOnlyList<ModuleDefinition> modules, string path)
    {
        RejectUnknownKeys(dto.UnknownKeys, path, "the directions");

        var allow = ReadPairs(dto.Allow, modules, JsonPositions.Join(path, "allow"));
        var forbid = ReadPairs(dto.Forbid, modules, JsonPositions.Join(path, "forbid"));

        return new LayerDirections(allow, forbid, dto.Allow != null, dto.Forbid != null) { NoCycles = dto.NoCycles };
    }

    private List<ModulePair> ReadPairs(List<string> texts, IReadOnlyList<ModuleDefinition> modules, string path)
    {
        var pairs = new List<ModulePair>();

        if(texts == null)
            return pairs;

        for(var i = 0; i < texts.Count; i++)
        {
            pairs.Add(ReadPair(texts[i], modules, path + "[" + i + "]"));
        }

        return pairs;
    }

    private ModulePair ReadPair(string text, IReadOnlyList<ModuleDefinition> modules, string path)
    {
        var pair = text.AsSpan();
        var separator = pair.IndexOf(DirectionSeparator, StringComparison.Ordinal);

        if(separator < 0)
            throw InvalidPair(path);

        var from = pair.Slice(0, separator).Trim();
        var to = pair.Slice(separator + DirectionSeparator.Length).Trim();

        if(from.IsEmpty || to.IsEmpty || to.IndexOf(DirectionSeparator, StringComparison.Ordinal) >= 0)
            throw InvalidPair(path);

        CheckModule(from, modules, path);
        CheckModule(to, modules, path);

        if(from.Equals(to, StringComparison.Ordinal))
            throw _positions.ErrorAt(path, "A direction joins two different modules; a module may always use itself.");

        return new ModulePair(from.ToString(), to.ToString());
    }

    private SettingsException InvalidPair(string path)
    {
        return _positions.ErrorAt(path, "A direction is written from -> to, with the names of two modules, such as web -> app.");
    }

    private void CheckModule(ReadOnlySpan<char> name, IReadOnlyList<ModuleDefinition> modules, string path)
    {
        foreach(var module in modules)
        {
            if(name.Equals(module.Name, StringComparison.Ordinal))
                return;
        }

        var names = new List<string>();

        foreach(var module in modules)
        {
            names.Add(module.Name);
        }

        throw _positions.ErrorAt(path, $"'{name.ToString()}' is not a module. Known modules: {string.Join(", ", names)}.");
    }
}