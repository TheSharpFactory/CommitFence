using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CF.Tests.Rules.Support;

/// <summary>
/// Judges a JSON text against a schema, for the keywords the generated settings schema uses and no others: a keyword
/// it does not know stops the test, so that the schema cannot use one that the check silently skips.
/// </summary>
/// <remarks>
/// Values are compared as JSON values, not as spelled: an escaped text equals the same text written plainly, and a number
/// is a whole number when its value is, as in the draft. Patterns run with the ECMAScript option, as an editor's do, and
/// a $ matches only at the very end of the text.
/// </remarks>
internal sealed class MiniSchemaValidator
{
    private static string DefsPrefix { get; } = "#/$defs/";

    private static readonly HashSet<string> _annotations = new HashSet<string>(new string[] { "$schema", "$id", "$defs", "title", "description", "enumDescriptions", "then" }, StringComparer.Ordinal);

    private readonly JsonElement _root;

    public MiniSchemaValidator(JsonElement root)
    {
        _root = root;
    }

    public bool IsValid(string text)
    {
        using(var document = JsonDocument.Parse(text))
        {
            return Check(_root, document.RootElement);
        }
    }

    private bool Check(JsonElement schema, JsonElement value)
    {
        foreach(var keyword in schema.EnumerateObject())
        {
            if(!Holds(keyword, schema, value))
                return false;
        }

        return true;
    }

    private bool Holds(JsonProperty keyword, JsonElement schema, JsonElement value)
    {
        var argument = keyword.Value;

        if(string.CompareOrdinal(keyword.Name, "$ref") == 0)
            return Check(Resolve(argument.GetString()), value);

        if(string.CompareOrdinal(keyword.Name, "type") == 0)
            return TypeHolds(argument, value);

        if(string.CompareOrdinal(keyword.Name, "enum") == 0)
            return ContainsValue(argument, value);

        if(string.CompareOrdinal(keyword.Name, "const") == 0)
            return SameValue(argument, value);

        if(string.CompareOrdinal(keyword.Name, "pattern") == 0)
            return value.ValueKind != JsonValueKind.String || Matches(value.GetString(), argument.GetString());

        if(string.CompareOrdinal(keyword.Name, "required") == 0)
            return HasRequiredProperties(argument, value);

        if(string.CompareOrdinal(keyword.Name, "properties") == 0)
            return value.ValueKind != JsonValueKind.Object || PropertiesHold(argument, value);

        if(string.CompareOrdinal(keyword.Name, "additionalProperties") == 0)
            return value.ValueKind != JsonValueKind.Object || OthersHold(argument, schema, value);

        if(string.CompareOrdinal(keyword.Name, "propertyNames") == 0)
            return PropertyNamesMatch(argument, value);

        if(string.CompareOrdinal(keyword.Name, "items") == 0)
            return ItemsHold(argument, value);

        if(string.CompareOrdinal(keyword.Name, "minItems") == 0)
            return value.ValueKind != JsonValueKind.Array || value.GetArrayLength() >= argument.GetInt32();

        if(string.CompareOrdinal(keyword.Name, "minProperties") == 0)
            return value.ValueKind != JsonValueKind.Object || CountProperties(value) >= argument.GetInt32();

        if(string.CompareOrdinal(keyword.Name, "maxProperties") == 0)
            return value.ValueKind != JsonValueKind.Object || CountProperties(value) <= argument.GetInt32();

        if(string.CompareOrdinal(keyword.Name, "minimum") == 0)
            return !IsNumber(value) || NumberOf(value) >= NumberOf(argument);

        if(string.CompareOrdinal(keyword.Name, "maximum") == 0)
            return !IsNumber(value) || NumberOf(value) <= NumberOf(argument);

        if(string.CompareOrdinal(keyword.Name, "anyOf") == 0)
            return AnyOptionHolds(argument, value);

        if(string.CompareOrdinal(keyword.Name, "oneOf") == 0)
            return OneOptionHolds(argument, value);

        if(string.CompareOrdinal(keyword.Name, "allOf") == 0)
            return AllOptionsHold(argument, value);

        if(string.CompareOrdinal(keyword.Name, "if") == 0)
            return !Check(argument, value) || !schema.TryGetProperty("then", out var then) || Check(then, value);

        if(_annotations.Contains(keyword.Name))
            return true;

        throw new NotSupportedException("The check does not know the keyword " + keyword.Name);
    }

    private JsonElement Resolve(string reference)
    {
        return _root.GetProperty("$defs").GetProperty(reference.AsSpan().Slice(DefsPrefix.Length));
    }

    private static bool TypeHolds(JsonElement argument, JsonElement value)
    {
        if(argument.ValueKind != JsonValueKind.Array)
            return IsOfType(argument.GetString(), value);

        foreach(var name in argument.EnumerateArray())
        {
            if(IsOfType(name.GetString(), value))
                return true;
        }

        return false;
    }

    private static bool IsOfType(string name, JsonElement value)
    {
        if(string.CompareOrdinal(name, "object") == 0)
            return value.ValueKind == JsonValueKind.Object;

        if(string.CompareOrdinal(name, "array") == 0)
            return value.ValueKind == JsonValueKind.Array;

        if(string.CompareOrdinal(name, "string") == 0)
            return value.ValueKind == JsonValueKind.String;

        if(string.CompareOrdinal(name, "boolean") == 0)
            return value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.False;

        if(string.CompareOrdinal(name, "number") == 0)
            return IsNumber(value);

        if(string.CompareOrdinal(name, "integer") == 0)
            return IsNumber(value) && decimal.Truncate(NumberOf(value)) == NumberOf(value);

        throw new NotSupportedException("The check does not know the type " + name);
    }

    private static bool IsNumber(JsonElement value)
    {
        return value.ValueKind == JsonValueKind.Number;
    }

    /// <summary>The value of a number; one too large for a decimal is held at the decimal's own limit.</summary>
    private static decimal NumberOf(JsonElement number)
    {
        var text = number.GetRawText();

        if(decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            return value;

        return text.StartsWith('-') ? decimal.MinValue : decimal.MaxValue;
    }

    /// <summary>JSON equality: the same kind and the same value, however the value was spelled.</summary>
    private static bool SameValue(JsonElement first, JsonElement second)
    {
        if(first.ValueKind != second.ValueKind)
            return false;

        switch(first.ValueKind)
        {
            case JsonValueKind.String:
                return string.CompareOrdinal(first.GetString(), second.GetString()) == 0;
            case JsonValueKind.Number:
                return NumberOf(first) == NumberOf(second);
            case JsonValueKind.Array:
                return SameArray(first, second);
            case JsonValueKind.Object:
                return SameObject(first, second);
            default:
                return true;
        }
    }

    private static bool SameArray(JsonElement first, JsonElement second)
    {
        if(first.GetArrayLength() != second.GetArrayLength())
            return false;

        var firstItems = first.EnumerateArray();
        var secondItems = second.EnumerateArray();

        while(firstItems.MoveNext() && secondItems.MoveNext())
        {
            if(!SameValue(firstItems.Current, secondItems.Current))
                return false;
        }

        return true;
    }

    private static bool SameObject(JsonElement first, JsonElement second)
    {
        if(CountProperties(first) != CountProperties(second))
            return false;

        foreach(var property in first.EnumerateObject())
        {
            if(!second.TryGetProperty(property.Name, out var other) || !SameValue(property.Value, other))
                return false;
        }

        return true;
    }

    private static bool ContainsValue(JsonElement options, JsonElement value)
    {
        foreach(var item in options.EnumerateArray())
        {
            if(SameValue(item, value))
                return true;
        }

        return false;
    }

    private static bool HasRequiredProperties(JsonElement requiredNames, JsonElement value)
    {
        if(value.ValueKind != JsonValueKind.Object)
            return true;

        foreach(var name in requiredNames.EnumerateArray())
        {
            if(!value.TryGetProperty(name.GetString(), out _))
                return false;
        }

        return true;
    }

    private static bool PropertyNamesMatch(JsonElement argument, JsonElement value)
    {
        if(value.ValueKind != JsonValueKind.Object)
            return true;

        var pattern = argument.GetProperty("pattern").GetString();

        foreach(var property in value.EnumerateObject())
        {
            if(!Matches(property.Name, pattern))
                return false;
        }

        return true;
    }

    private bool ItemsHold(JsonElement itemSchema, JsonElement value)
    {
        if(value.ValueKind != JsonValueKind.Array)
            return true;

        foreach(var item in value.EnumerateArray())
        {
            if(!Check(itemSchema, item))
                return false;
        }

        return true;
    }

    private static int CountProperties(JsonElement value)
    {
        var count = 0;

        foreach(var property in value.EnumerateObject())
        {
            count++;
        }

        return count;
    }

    private bool AnyOptionHolds(JsonElement options, JsonElement value)
    {
        foreach(var option in options.EnumerateArray())
        {
            if(Check(option, value))
                return true;
        }

        return false;
    }

    private bool OneOptionHolds(JsonElement options, JsonElement value)
    {
        var matches = 0;

        foreach(var option in options.EnumerateArray())
        {
            if(Check(option, value))
                matches++;
        }

        return matches == 1;
    }

    private bool AllOptionsHold(JsonElement options, JsonElement value)
    {
        foreach(var option in options.EnumerateArray())
        {
            if(!Check(option, value))
                return false;
        }

        return true;
    }

    private static bool Matches(string text, string pattern)
    {
        return Regex.IsMatch(text, WithStrictEnd(pattern), RegexOptions.ECMAScript | RegexOptions.CultureInvariant);
    }

    /// <summary>A $ outside a character class matches before a final newline in .NET and only at the end in ECMAScript.</summary>
    private static string WithStrictEnd(string pattern)
    {
        var strict = new StringBuilder();

        for(var i = 0; i < pattern.Length; i++)
        {
            var letter = pattern[i];

            if(letter == '\\' && i + 1 < pattern.Length)
            {
                strict.Append(letter).Append(pattern[++i]);
            }
            else if(letter == '$')
            {
                strict.Append("(?![\\s\\S])");
            }
            else
            {
                strict.Append(letter);
            }
        }

        return strict.ToString();
    }

    private bool PropertiesHold(JsonElement declared, JsonElement value)
    {
        foreach(var property in value.EnumerateObject())
        {
            if(declared.TryGetProperty(property.Name, out var schema) && !Check(schema, property.Value))
                return false;
        }

        return true;
    }

    private bool OthersHold(JsonElement argument, JsonElement schema, JsonElement value)
    {
        var hasDeclared = schema.TryGetProperty("properties", out var declared);

        foreach(var property in value.EnumerateObject())
        {
            if(hasDeclared && declared.TryGetProperty(property.Name, out _))
                continue;

            if(argument.ValueKind == JsonValueKind.False)
                return false;

            if(!Check(argument, property.Value))
                return false;
        }

        return true;
    }
}