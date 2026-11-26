using System.Text.Json;
using System.Text.RegularExpressions;

namespace CF.Tests.Rules.Support;

/// <summary>
/// Judges a JSON text against a schema, for the keywords the generated settings schema uses and no others: a keyword
/// it does not know stops the test, so that the schema cannot use one that the check silently skips.
/// </summary>
internal sealed class MiniSchemaValidator
{
    private static readonly HashSet<string> _annotations = new HashSet<string>(["$schema", "$id", "$defs", "title", "description", "enumDescriptions", "then"], StringComparer.Ordinal);

    private readonly JsonElement _root;

    public MiniSchemaValidator(JsonElement root)
    {
        _root = root;
    }

    public bool IsValid(string text)
    {
        using var document = JsonDocument.Parse(text);
        return Check(_root, document.RootElement);
    }

    private bool Check(JsonElement schema, JsonElement value)
    {
        return schema.EnumerateObject().All(keyword => Holds(keyword, schema, value));
    }

    private bool Holds(JsonProperty keyword, JsonElement schema, JsonElement value)
    {
        var argument = keyword.Value;
        switch(keyword.Name)
        {
            case "$ref":
                return Check(Resolve(argument.GetString()!), value);
            case "type":
                return TypeHolds(argument, value);
            case "enum":
                return argument.EnumerateArray().Any(item => item.GetRawText() == value.GetRawText());
            case "const":
                return argument.GetRawText() == value.GetRawText();
            case "pattern":
                return value.ValueKind != JsonValueKind.String || Regex.IsMatch(value.GetString()!, argument.GetString()!);
            case "required":
                return value.ValueKind != JsonValueKind.Object || argument.EnumerateArray().All(name => value.TryGetProperty(name.GetString()!, out _));
            case "properties":
                return value.ValueKind != JsonValueKind.Object || PropertiesHold(argument, value);
            case "additionalProperties":
                return value.ValueKind != JsonValueKind.Object || OthersHold(argument, schema, value);
            case "propertyNames":
                return value.ValueKind != JsonValueKind.Object || value.EnumerateObject().All(property => Regex.IsMatch(property.Name, argument.GetProperty("pattern").GetString()!));
            case "items":
                return value.ValueKind != JsonValueKind.Array || value.EnumerateArray().All(item => Check(argument, item));
            case "minItems":
                return value.ValueKind != JsonValueKind.Array || value.GetArrayLength() >= argument.GetInt32();
            case "minProperties":
                return value.ValueKind != JsonValueKind.Object || value.EnumerateObject().Count() >= argument.GetInt32();
            case "maxProperties":
                return value.ValueKind != JsonValueKind.Object || value.EnumerateObject().Count() <= argument.GetInt32();
            case "anyOf":
                return argument.EnumerateArray().Any(option => Check(option, value));
            case "oneOf":
                return argument.EnumerateArray().Count(option => Check(option, value)) == 1;
            case "allOf":
                return argument.EnumerateArray().All(part => Check(part, value));
            case "if":
                return !Check(argument, value) || !schema.TryGetProperty("then", out var then) || Check(then, value);
            default:
                return _annotations.Contains(keyword.Name) ? true : throw new NotSupportedException("The check does not know the keyword " + keyword.Name);
        }
    }

    private JsonElement Resolve(string reference)
    {
        const string prefix = "#/$defs/";
        return _root.GetProperty("$defs").GetProperty(reference[prefix.Length..]);
    }

    private static bool TypeHolds(JsonElement argument, JsonElement value)
    {
        var names = argument.ValueKind == JsonValueKind.Array ? argument.EnumerateArray().Select(name => name.GetString()!) : [argument.GetString()!];
        return names.Any(name => IsOfType(name, value));
    }

    private static bool IsOfType(string name, JsonElement value)
    {
        return name switch
        {
            "object" => value.ValueKind == JsonValueKind.Object,
            "array" => value.ValueKind == JsonValueKind.Array,
            "string" => value.ValueKind == JsonValueKind.String,
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
            _ => throw new NotSupportedException("The check does not know the type " + name)
        };
    }

    private bool PropertiesHold(JsonElement declared, JsonElement value)
    {
        return value.EnumerateObject().All(property => !declared.TryGetProperty(property.Name, out var schema) || Check(schema, property.Value));
    }

    private bool OthersHold(JsonElement argument, JsonElement schema, JsonElement value)
    {
        var others = value.EnumerateObject().Where(property => !schema.TryGetProperty("properties", out var declared) || !declared.TryGetProperty(property.Name, out _));
        if(argument.ValueKind == JsonValueKind.False)
            return !others.Any();

        return others.All(property => Check(argument, property.Value));
    }
}
