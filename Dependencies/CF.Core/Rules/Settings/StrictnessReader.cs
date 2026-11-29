using System.Text.Json;
using CF.Core.Findings;

namespace CF.Core.Rules.Settings;

/// <summary>Reads the two supported shapes of the strictness key.</summary>
internal sealed class StrictnessReader
{
    private readonly JsonPositions _positions;

    public StrictnessReader(JsonPositions positions)
    {
        _positions = positions;
    }

    public Strictness Read(JsonElement value)
    {
        if(value.ValueKind == JsonValueKind.Undefined)
            return null;

        if(value.ValueKind == JsonValueKind.Object)
            return ReadCustom(value);

        var preset = value.ValueKind == JsonValueKind.String ? Strictness.ReadPreset(value.GetString()) : null;

        if(!preset.HasValue)
            throw _positions.ErrorAt("strictness", "Strictness must be 'quiet', 'standard', 'strict', or a custom mapping.");

        return Strictness.For(preset.Value);
    }

    private Strictness ReadCustom(JsonElement value)
    {
        foreach(var property in value.EnumerateObject())
        {
            if(!property.NameEquals(StrictnessText.Error) && !property.NameEquals(StrictnessText.Warning) && !property.NameEquals(StrictnessText.Suggestion))
                throw _positions.ErrorAt(JsonPositions.Join("strictness", property.Name), $"The key '{property.Name}' is not known in the strictness mapping.");
        }

        return new Strictness(StrictnessPreset.Custom, ReadEffect(value, StrictnessText.Error), ReadEffect(value, StrictnessText.Warning), ReadEffect(value, StrictnessText.Suggestion));
    }

    private Severity? ReadEffect(JsonElement value, string name)
    {
        if(!value.TryGetProperty(name, out var effect))
            throw _positions.ErrorAt("strictness", $"The strictness mapping needs a value for '{name}'.");

        if(effect.ValueKind == JsonValueKind.String)
        {
            if(effect.ValueEquals(StrictnessText.Block))
                return Severity.Block;

            if(effect.ValueEquals(StrictnessText.Warn))
                return Severity.Warn;

            if(effect.ValueEquals(StrictnessText.Off))
                return null;
        }

        throw _positions.ErrorAt(JsonPositions.Join("strictness", name), $"The effect of '{name}' must be 'block', 'warn', or 'off'.");
    }
}