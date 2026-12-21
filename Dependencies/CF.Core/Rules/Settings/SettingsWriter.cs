using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using CF.Core.Findings;
using CF.Core.Structure;

namespace CF.Core.Rules.Settings;

/// <summary>
/// Writes the settings as the text of commitfence.json in one stable layout: four spaces of indent, a conditions object
/// or a short list on one line, everything else one item to a line.
/// </summary>
/// <remarks>
/// The same settings always give the same text.
/// </remarks>
internal sealed class SettingsWriter
{
    private static string Indent { get; } = "    ";

    private readonly string _newline;

    public SettingsWriter(string newline)
    {
        _newline = newline;
    }

    public string Write(RuleSettings settings, string featureVersion = null)
    {
        var parts = new List<string>();

        if(settings.Schema != null)
            parts.Add(Indent + "\"$schema\": " + JsonText.Quote(settings.Schema));

        var requires = featureVersion == null ? settings.Requires : featureVersion;

        if(requires != null)
            parts.Add(Indent + "\"requires\": " + JsonText.Quote(requires));

        if(settings.ConfiguredStrictness != null)
            parts.Add(Indent + "\"strictness\": " + WriteStrictness(settings.ConfiguredStrictness));

        if(settings.Extends.Count > 0)
            parts.Add(Indent + "\"extends\": " + WriteStrings(settings.Extends));

        if(settings.ExcludeFolders.Count > 0)
            parts.Add(Indent + "\"excludeFolders\": " + WriteStrings(settings.ExcludeFolders));

        parts.Add(WriteRules(settings.Entries));
        if(settings.Structure != StructureRules.None)
            parts.Add(Indent + "\"structure\": " + WriteStructure(settings.Structure));

        return "{" + _newline + string.Join("," + _newline, parts) + _newline + "}" + _newline;
    }

    private static string WriteStrictness(Strictness strictness)
    {
        if(strictness.Preset != StrictnessPreset.Custom)
            return JsonText.Quote(strictness.Preset.ToString().ToLowerInvariant());

        return $"{{ \"{StrictnessText.Error}\": {WriteEffect(strictness.Error)}, \"{StrictnessText.Warning}\": {WriteEffect(strictness.Warning)}, \"{StrictnessText.Suggestion}\": {WriteEffect(strictness.Suggestion)} }}";
    }

    private static string WriteEffect(Severity? effect)
    {
        return JsonText.Quote(effect.HasValue ? effect.Value.ToString().ToLowerInvariant() : StrictnessText.Off);
    }

    private string WriteRules(IReadOnlyList<RuleEntry> entries)
    {
        if(entries.Count == 0)
            return Indent + "\"rules\": []";

        var items = new List<string>();

        foreach(var entry in entries)
        {
            items.Add(WriteEntry(entry));
        }

        return Indent + "\"rules\": [" + _newline + string.Join("," + _newline, items) + _newline + Indent + "]";
    }

    private string WriteEntry(RuleEntry entry)
    {
        if(!entry.IsSwitch)
            return WriteRule(entry.Rule);

        return Indent + Indent + "{ \"id\": " + JsonText.Quote(entry.Id) + ", \"enabled\": " + (entry.SwitchedOn ? "true" : "false") + " }";
    }

    private string WriteRule(RuleDefinition rule)
    {
        var inner = Indent + Indent + Indent;
        var lines = RuleLines(rule);

        for(var i = 0; i < lines.Count; i++)
        {
            lines[i] = inner + lines[i];
        }

        return Indent + Indent + "{" + _newline + string.Join("," + _newline, lines) + _newline + Indent + Indent + "}";
    }

    private static List<string> RuleLines(RuleDefinition rule)
    {
        var lines = new List<string>
        {
            "\"id\": " + JsonText.Quote(rule.Id),
            "\"language\": " + JsonText.Quote(rule.Language),
            "\"for\": " + JsonText.Quote(rule.ArtifactType),
            "\"severity\": " + JsonText.Quote(rule.Severity == Severity.Block ? "block" : "warn")
        };

        if(!rule.Enabled)
            lines.Add("\"enabled\": false");

        lines.Add("\"title\": " + JsonText.Quote(rule.Title));
        AddConditions(lines, "where", rule.Where);
        AddConditions(lines, "require", rule.Require);
        if(rule.Forbid)
            lines.Add("\"forbid\": true");

        if(rule.Paths.Count > 0)
            lines.Add("\"paths\": " + WriteStrings(rule.Paths));

        if(rule.Message != null)
            lines.Add("\"message\": " + JsonText.Quote(rule.Message));

        if(rule.Why != null)
            lines.Add("\"why\": " + JsonText.Quote(rule.Why));

        return lines;
    }

    private static string WriteStrings(IReadOnlyList<string> values)
    {
        var items = new List<string>();

        foreach(var value in values)
        {
            items.Add(JsonText.Quote(value));
        }

        return JsonText.InlineArray(items);
    }

    private static void AddConditions(List<string> lines, string key, IReadOnlyList<RuleCondition> conditions)
    {
        if(conditions.Count == 0)
            return;

        var entries = ConditionEntries(conditions);

        lines.Add($"\"{key}\": {{ {string.Join(", ", entries)} }}");
    }

    private static IEnumerable<string> ConditionEntries(IReadOnlyList<RuleCondition> conditions)
    {
        var byProperty = CollectConditionsByProperty(conditions);

        foreach(var condition in conditions)
        {
            var name = JsonText.Quote(condition.PropertyName);

            if(!byProperty.TryGetValue(condition.PropertyName, out var range) || !IsRange(range))
            {
                yield return name + ": " + WriteCondition(condition);
                continue;
            }

            if(ReferenceEquals(range[0], condition))
                yield return name + ": " + WriteComparisonObject(range);
        }
    }

    private static Dictionary<string, List<RuleCondition>> CollectConditionsByProperty(IReadOnlyList<RuleCondition> conditions)
    {
        var groups = new Dictionary<string, List<RuleCondition>>(StringComparer.Ordinal);

        foreach(var condition in conditions)
        {
            var name = condition.PropertyName;

            if(!groups.TryGetValue(name, out var group))
            {
                group = new List<RuleCondition>();
                groups.Add(name, group);
            }

            group.Add(condition);
        }

        return groups;
    }

    private static bool IsRange(List<RuleCondition> conditions)
    {
        if(conditions.Count != 2)
            return false;

        var first = conditions[0].Comparison;
        var second = conditions[1].Comparison;

        return (first == Comparison.AtLeast && second == Comparison.AtMost)
            || (first == Comparison.AtMost && second == Comparison.AtLeast);
    }

    private static string WriteCondition(RuleCondition condition)
    {
        return RuleComparisons.ObjectKey(condition.Comparison) == null
            ? WriteOperand(condition)
            : WriteComparisonObject(new RuleCondition[] { condition });
    }

    private static string WriteComparisonObject(IReadOnlyList<RuleCondition> conditions)
    {
        var entries = new List<string>();

        foreach(var condition in conditions)
        {
            entries.Add(JsonText.Quote(RuleComparisons.ObjectKey(condition.Comparison)) + ": " + WriteOperand(condition));
        }

        return "{ " + string.Join(", ", entries) + " }";
    }

    private static string WriteOperand(RuleCondition condition)
    {
        if(condition.Comparison == Comparison.IsOneOf || (condition.Comparison == Comparison.IsNot && condition.IsList))
        {
            var values = new List<string>();

            foreach(var value in condition.ExpectedValues)
            {
                values.Add(JsonText.Value(value));
            }

            return "[" + string.Join(", ", values) + "]";
        }

        return JsonText.Value(condition.ExpectedValues[0]);
    }

    public string ReplaceStructure(string settingsText, StructureRules structure)
    {
        var bytes = Encoding.UTF8.GetBytes(settingsText);
        var reader = new Utf8JsonReader(bytes);

        reader.Read();
        var insertAt = (int)reader.BytesConsumed;
        var hasProperties = false;

        while(reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var isStructure = reader.ValueTextEquals("structure"u8);

            reader.Read();
            var start = (int)reader.TokenStartIndex;

            reader.Skip();
            insertAt = (int)reader.BytesConsumed;
            if(isStructure)
                return Encoding.UTF8.GetString(bytes.AsSpan(0, start)) + WriteStructure(structure) + Encoding.UTF8.GetString(bytes.AsSpan(insertAt));

            hasProperties = true;
        }

        var separator = hasProperties ? "," : string.Empty;
        var suffix = Encoding.UTF8.GetString(bytes.AsSpan(insertAt));

        if(!suffix.StartsWith(_newline, StringComparison.Ordinal))
            suffix = _newline + suffix;

        return Encoding.UTF8.GetString(bytes.AsSpan(0, insertAt)) + separator + _newline + Indent
            + "\"structure\": " + WriteStructure(structure) + suffix;
    }

    /// <summary>
    /// The text with the requires key set to the version: its value replaced where the key is, otherwise a new line
    /// after the $schema line or first in the file. The rest of the text is not touched.
    /// </summary>
    public string SetRequires(string settingsText, string version)
    {
        return SetProperty(settingsText, "requires", JsonText.Quote(version));
    }

    public string SetStrictness(string settingsText, Strictness strictness)
    {
        return SetProperty(settingsText, "strictness", WriteStrictness(strictness));
    }

    private string SetProperty(string settingsText, string key, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(settingsText);
        var reader = new Utf8JsonReader(bytes);

        reader.Read();
        var afterBrace = (int)reader.BytesConsumed;
        var afterSchema = -1;
        var hasProperties = false;

        while(reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var isKey = reader.ValueTextEquals(key);
            var isSchema = reader.ValueTextEquals("$schema"u8);

            reader.Read();
            var start = (int)reader.TokenStartIndex;

            reader.Skip();
            var end = (int)reader.BytesConsumed;

            if(isKey)
                return Encoding.UTF8.GetString(bytes.AsSpan(0, start)) + value + Encoding.UTF8.GetString(bytes.AsSpan(end));

            if(isSchema)
                afterSchema = end;

            hasProperties = true;
        }

        var line = Indent + JsonText.Quote(key) + ": " + value;

        if(afterSchema >= 0)
            return Encoding.UTF8.GetString(bytes.AsSpan(0, afterSchema)) + "," + _newline + line + Encoding.UTF8.GetString(bytes.AsSpan(afterSchema));

        return Encoding.UTF8.GetString(bytes.AsSpan(0, afterBrace)) + _newline + line + (hasProperties ? "," : string.Empty) + Encoding.UTF8.GetString(bytes.AsSpan(afterBrace));
    }

    public string WriteStructure(StructureRules structure)
    {
        var modules = new List<string>();

        foreach(var module in structure.Modules)
        {
            modules.Add(WriteModule(module));
        }

        var fields = new List<string>
        {
            "\"modules\": " + WriteObject(modules, Indent + Indent),
            "\"directions\": " + WriteDirections(structure.Directions)
        };

        if(structure.References != null)
            fields.Add("\"references\": " + WriteRawRules(structure.References));

        if(structure.Layout != null)
            fields.Add("\"layout\": " + WriteRawRules(structure.Layout));

        return WriteObject(fields, Indent);
    }

    private static string WriteRawRules(IReadOnlyList<JsonElement> rules)
    {
        var items = new List<string>();

        foreach(var rule in rules)
        {
            items.Add(rule.GetRawText());
        }

        return JsonText.InlineArray(items);
    }

    private string WriteObject(List<string> fields, string indent)
    {
        var indented = new List<string>();

        foreach(var field in fields)
        {
            indented.Add(indent + Indent + field);
        }

        var lines = string.Join("," + _newline, indented);

        return lines.Length == 0 ? "{}" : "{" + _newline + lines + _newline + indent + "}";
    }

    private static string WriteModule(ModuleDefinition module)
    {
        var selectors = new List<string>();

        foreach(var selector in module.Selectors)
        {
            selectors.Add(JsonText.Quote(selector.ToString()));
        }

        return JsonText.Quote(module.Name) + ": " + (selectors.Count == 0 ? "[]" : JsonText.InlineArray(selectors));
    }

    private string WriteDirections(LayerDirections directions)
    {
        var lists = new List<string>();

        if(directions.HasAllowList)
            lists.Add(WritePairs("allow", directions.Allow));

        if(directions.HasForbidList)
            lists.Add(WritePairs("forbid", directions.Forbid));

        if(directions.NoCycles.HasValue)
            lists.Add("\"noCycles\": " + (directions.NoCycles.Value ? "true" : "false"));

        return WriteObject(lists, Indent + Indent);
    }

    private string WritePairs(string key, IReadOnlyList<ModulePair> pairs)
    {
        if(pairs.Count == 0)
            return $"\"{key}\": []";

        var lines = new List<string>();

        foreach(var pair in pairs)
        {
            lines.Add(Indent + Indent + Indent + Indent + JsonText.Quote(pair.ToString()));
        }

        return $"\"{key}\": [" + _newline + string.Join("," + _newline, lines) + _newline + Indent + Indent + Indent + "]";
    }
}