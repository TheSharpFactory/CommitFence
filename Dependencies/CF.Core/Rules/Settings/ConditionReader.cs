using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using CF.Core.Code;

namespace CF.Core.Rules.Settings;

/// <summary>
/// Turns the where or the require object of a rule into conditions, checking each against the artifact type's catalog.
/// </summary>
internal sealed class ConditionReader
{
    private readonly JsonPositions _positions;

    public ConditionReader(JsonPositions positions)
    {
        _positions = positions;
    }

    public IReadOnlyList<RuleCondition> Read(Dictionary<string, JsonElement> entries, ArtifactType artifactType, string path)
    {
        var conditions = new List<RuleCondition>();

        if(entries == null)
            return conditions;

        if(entries.Count == 0)
            throw _positions.ErrorAt(path, $"'{LastKey(path)}' holds no conditions; leave it out instead.");

        foreach(var entry in entries)
        {
            ReadCondition(conditions, entry, artifactType, JsonPositions.Join(path, entry.Key));
        }

        return conditions;
    }

    private static string LastKey(string path)
    {
        var text = path.AsSpan();

        return text.Slice(text.LastIndexOf('.') + 1).ToString();
    }

    private void ReadCondition(List<RuleCondition> conditions, KeyValuePair<string, JsonElement> entry, ArtifactType artifactType, string path)
    {
        var descriptor = artifactType.FindProperty(entry.Key);

        if(descriptor == null)
            throw _positions.ErrorAt(path, UnknownPropertyMessage(entry.Key, artifactType));

        var property = new ConditionProperty(descriptor, artifactType.Name);
        var element = entry.Value;

        switch(element.ValueKind)
        {
            case JsonValueKind.Object:
                conditions.AddRange(ReadObject(element, property, path));
                break;
            case JsonValueKind.Array:
                conditions.Add(ReadList(element, property, path, Comparison.IsOneOf));
                break;
            default:
                conditions.Add(new RuleCondition(entry.Key, Comparison.Is, new PropertyValue[] { ReadValue(element, property, path) }));
                break;
        }
    }

    private List<RuleCondition> ReadObject(JsonElement element, ConditionProperty property, string path)
    {
        var conditions = new List<RuleCondition>();
        var descriptor = property.Descriptor;

        foreach(var entry in element.EnumerateObject())
        {
            var entryPath = JsonPositions.Join(path, entry.Name);
            var comparison = RuleComparisons.FromObjectKey(entry.Name);

            if(!comparison.HasValue)
                throw _positions.ErrorAt(entryPath, $"The comparison '{entry.Name}' is not known.");

            if(!RuleComparisons.For(descriptor.ValueType).Contains(comparison.Value))
                throw _positions.ErrorAt(entryPath, $"The property '{descriptor.Name}' of {property.ArtifactTypeName} cannot use '{entry.Name}'.");

            conditions.Add(ReadOperand(entry.Value, property, entryPath, comparison.Value));
        }

        CheckObject(conditions, path, descriptor.Name);
        return conditions;
    }

    private RuleCondition ReadOperand(JsonElement operand, ConditionProperty property, string path, Comparison comparison)
    {
        if(comparison == Comparison.IsNot && operand.ValueKind == JsonValueKind.Array)
            return ReadList(operand, property, path, comparison);

        var value = ReadValue(operand, property, path, checkAllowedValues: comparison != Comparison.Matches);

        return new RuleCondition(property.Descriptor.Name, comparison, new PropertyValue[] { value });
    }

    private void CheckObject(List<RuleCondition> conditions, string path, string name)
    {
        if(conditions.Count == 1)
            return;

        if(conditions.Count == 2)
        {
            var first = conditions[0];
            var second = conditions[1];
            var lower = first.Comparison == Comparison.AtLeast ? first : second;
            var upper = first.Comparison == Comparison.AtLeast ? second : first;

            if(lower.Comparison == Comparison.AtLeast && upper.Comparison == Comparison.AtMost)
            {
                if(lower.ExpectedValues[0].Number > upper.ExpectedValues[0].Number)
                    throw _positions.ErrorAt(JsonPositions.Join(path, "atLeast"), $"The range for '{name}' has 'atLeast' above 'atMost'.");

                return;
            }
        }

        throw _positions.ErrorAt(path, $"Give one comparison for '{name}', or use 'atLeast' and 'atMost' together.");
    }

    private RuleCondition ReadList(JsonElement array, ConditionProperty property, string path, Comparison comparison)
    {
        var values = new List<PropertyValue>();
        var index = 0;

        foreach(var element in array.EnumerateArray())
        {
            values.Add(ReadValue(element, property, path + "[" + index + "]"));
            index++;
        }

        if(values.Count == 0)
            throw _positions.ErrorAt(path, $"The list for '{property.Descriptor.Name}' is empty; give at least one value.");

        return new RuleCondition(property.Descriptor.Name, comparison, values, isList: true);
    }

    private PropertyValue ReadValue(JsonElement element, ConditionProperty property, string path, bool checkAllowedValues = true)
    {
        var value = ToValue(element);
        var descriptor = property.Descriptor;

        if(value == null || value.Type != descriptor.ValueType)
            throw _positions.ErrorAt(path, $"The property '{descriptor.Name}' of {property.ArtifactTypeName} takes {Describe(descriptor.ValueType)}.");

        if(checkAllowedValues && value.Type == PropertyValueType.Text && descriptor.AllowedValues.Count > 0 && !descriptor.AllowedValues.Contains(value.Text, StringComparer.Ordinal))
            throw _positions.ErrorAt(path, $"'{value.Text}' is not a value of '{descriptor.Name}'. Use one of: {string.Join(", ", descriptor.AllowedValues)}.");

        return value;
    }

    private static PropertyValue ToValue(JsonElement element)
    {
        switch(element.ValueKind)
        {
            case JsonValueKind.String:
                var text = element.GetString();

                return PropertyValue.FromText(text == null ? string.Empty : text);
            case JsonValueKind.True:
                return PropertyValue.FromBoolean(true);
            case JsonValueKind.False:
                return PropertyValue.FromBoolean(false);
            case JsonValueKind.Number:
                return element.TryGetInt64(out var number) ? PropertyValue.FromNumber(number) : null;
            default:
                return null;
        }
    }

    private static string Describe(PropertyValueType type)
    {
        switch(type)
        {
            case PropertyValueType.Text:
                return "text";
            case PropertyValueType.Number:
                return "a whole number";
            default:
                return "true or false";
        }
    }

    private static string UnknownPropertyMessage(string name, ArtifactType artifactType)
    {
        var names = new List<string>();

        foreach(var property in artifactType.Properties)
        {
            names.Add(property.Name);
        }

        var known = string.Join(", ", names);

        return $"'{name}' is not a property of {artifactType.Name}. Known properties: {known}.";
    }
}