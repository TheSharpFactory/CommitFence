using System;
using System.Collections.Generic;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.Tests.Rules.Support;

/// <summary>
/// Builds the JSON Schema of commitfence.json from the language's catalog and the comparison table, so that a property
/// added to the catalog cannot be released without the schema knowing it.
/// </summary>
/// <remarks>
/// The schema says what the settings reader accepts. What only the reader can judge stays out of it: a rule id used
/// twice (also across a repository's own entries and its on/off entries), a shared file named twice in extends, a key
/// given twice, a direction that names a module the file does not define, a range whose lower end is above
/// its upper end, and a whole number written with a fraction or an exponent (1.0, 1e0), which the reader refuses and a
/// schema cannot tell from 1. Texts that hold only a character on which the reader and an editor's regular expressions
/// disagree about white space (U+0085, U+FEFF) are judged differently too. CommitFence itself is the last word.
/// </remarks>
internal static class SettingsSchemaGenerator
{
    public static string Address { get; } = "https://commitfence.com/schema/commitfence.schema.json";

    private static string NonEmpty { get; } = "\\S";
    private static string SelectorPattern { get; } = "^(namespace|project|folder):[\\s\\S]+$";
    private static string DirectionPattern { get; } = "^(?!\\s*([\\s\\S]*?\\S)\\s*->\\s*\\1\\s*$)(?:(?!->)[\\s\\S])*(?!->)\\S(?:(?!->)[\\s\\S])*->(?:(?!->)[\\s\\S])*(?!->)\\S(?:(?!->)[\\s\\S])*$";
    private static long SmallestInteger { get; } = long.MinValue;
    private static long LargestInteger { get; } = long.MaxValue;
    private static string VersionPattern { get; } = "^[0-9]{1,6}(\\.[0-9]{1,6}){0,3}$";

    private static readonly string[] _strictnessKeys = new string[] { "error", "warning", "suggestion" };
    private static readonly string[] _ruleRequiredKeys = new string[] { "id", "language", "for", "severity", "title" };
    private static readonly string[] _ruleSwitchRequiredKeys = new string[] { "id", "enabled" };
    private static readonly string[] _languageAndForKeys = new string[] { "language", "for" };
    private static readonly string[] _rangeKeys = new string[] { "atLeast", "atMost" };

    private static readonly JsonSerializerOptions _writeOptions = new JsonSerializerOptions
    {
        WriteIndented = true,
        IndentSize = 2,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>The schema's text, two spaces of indent and a newline at the end.</summary>
    public static string Generate(string languageId, IArtifactCatalog catalog)
    {
        var definitions = new JsonObject
        {
            ["rule"] = RuleDefinition(languageId, catalog),
            ["ruleSwitch"] = RuleSwitchDefinition(),
            ["structure"] = StructureDefinition(),
            ["noNulls"] = NoNulls(),
            ["integerCondition"] = IntegerCondition(),
            ["booleanCondition"] = BooleanCondition(),
            ["textCondition"] = TextCondition(null)
        };

        foreach(var artifactType in catalog.ArtifactTypes)
        {
            definitions[ConditionsName(artifactType)] = ConditionsDefinition(artifactType);
        }

        var schema = new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["$id"] = Address,
            ["title"] = "CommitFence settings",
            ["description"] = "The settings file of a repository: the rules its pushes are reviewed by, how strict the .editorconfig words are, and the structure of its modules.",
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["properties"] = TopLevelProperties(),
            ["$defs"] = definitions
        };

        return schema.ToJsonString(_writeOptions) + "\n";
    }

    private static JsonObject TopLevelProperties()
    {
        return new JsonObject
        {
            ["$schema"] = new JsonObject
            {
                ["type"] = "string",
                ["description"] = "The address of this schema, for editors; CommitFence ignores it. A file that has it needs CommitFence 1.0.0.7 or newer."
            },
            ["requires"] = new JsonObject
            {
                ["type"] = "string",
                ["pattern"] = VersionPattern,
                ["description"] = "The lowest version of CommitFence the repository accepts: one to four numbers separated by dots, such as 1.0.0.6. An older program refuses to review. Saving a rule that needs a newer version raises it."
            },
            ["strictness"] = StrictnessSchema(),
            ["extends"] = new JsonObject
            {
                ["type"] = "array",
                ["description"] = "Shared rule files this repository takes its rules from, as paths relative to this file or absolute. Their rules come first, in this order, then the rules below. A rule below with the same id replaces the shared one; an entry below with only an id and enabled switches a shared rule on or off. A file that has it needs CommitFence 1.0.0.8 or newer.",
                ["items"] = PatternText("The path of one shared rule file: a file with rules only.", NonEmpty)
            },
            ["rules"] = new JsonObject
            {
                ["type"] = "array",
                ["description"] = "The code rules, in the order they are shown: whole rules, and entries that switch a shared rule on or off.",
                ["items"] = new JsonObject { ["oneOf"] = new JsonArray(Reference("rule"), Reference("ruleSwitch")) }
            },
            ["structure"] = Reference("structure", "The modules of the code and the directions allowed between them.")
        };
    }

    private static JsonObject StrictnessSchema()
    {
        var mapping = new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["required"] = Texts(_strictnessKeys),
            ["properties"] = new JsonObject
            {
                ["error"] = Effect("What an error of .editorconfig does to a push."),
                ["warning"] = Effect("What a warning of .editorconfig does to a push."),
                ["suggestion"] = Effect("What a suggestion of .editorconfig does to a push.")
            }
        };

        return new JsonObject
        {
            ["description"] = "What the severity words of .editorconfig do to a push: a preset, or a mapping of error, warning and suggestion. Without it, error blocks and warning and suggestion warn.",
            ["anyOf"] = new JsonArray(new JsonObject { ["enum"] = StrictnessNames() }, mapping)
        };
    }

    private static JsonObject Effect(string description)
    {
        return new JsonObject { ["description"] = description, ["enum"] = EffectNames() };
    }

    private static JsonObject RuleDefinition(string languageId, IArtifactCatalog catalog)
    {
        var types = catalog.ArtifactTypes;
        var forKey = new JsonObject
        {
            ["description"] = "The kind of code the rule is about.",
            ["enum"] = TypeNames(types),
            ["enumDescriptions"] = TypeDescriptions(types)
        };
        var properties = new JsonObject
        {
            ["id"] = PatternText("The team's own identifier of the rule, such as TEAM010. No two rules share one.", NonEmpty),
            ["language"] = new JsonObject { ["description"] = "The language the rule is for.", ["enum"] = Texts(new string[] { languageId }) },
            ["for"] = forKey,
            ["severity"] = new JsonObject { ["description"] = "Whether a break blocks the push or only warns.", ["enum"] = SeverityNames() },
            ["enabled"] = new JsonObject { ["type"] = "boolean", ["description"] = "Whether the rule is evaluated in a review. A rule that is off stays in the file and is shown, but never runs. The default is true." },
            ["title"] = PatternText("What the rule says, in a line.", NonEmpty),
            ["where"] = ConditionsKey("Which artifacts the rule looks at; every artifact when left out. Every condition here must hold."),
            ["require"] = ConditionsKey("What must hold of those artifacts. Every condition here must hold. Give either require or forbid."),
            ["forbid"] = new JsonObject { ["const"] = true, ["description"] = "True when no such artifact may exist at all. Give either forbid or require." },
            ["paths"] = new JsonObject
            {
                ["type"] = "array",
                ["description"] = "The files the rule applies to, as patterns with *, ** and ?; every file when left out.",
                ["items"] = new JsonObject { ["type"] = "string" }
            },
            ["message"] = new JsonObject { ["type"] = "string", ["description"] = "The message of a finding, when the team wants other words than the title." },
            ["why"] = new JsonObject { ["type"] = "string", ["description"] = "Why the team has the rule." }
        };

        return new JsonObject
        {
            ["type"] = "object",
            ["description"] = "One code rule: for an artifact type, where some conditions hold, require that others hold or forbid it.",
            ["additionalProperties"] = false,
            ["required"] = Texts(_ruleRequiredKeys),
            ["properties"] = properties,
            ["oneOf"] = new JsonArray(RequiredKey("require"), RequiredKey("forbid")),
            ["allOf"] = AllTypes(languageId, types)
        };
    }

    private static JsonObject RuleSwitchDefinition()
    {
        return new JsonObject
        {
            ["type"] = "object",
            ["description"] = "Switches a rule of a shared file on or off: the id of that rule and enabled, and nothing else.",
            ["additionalProperties"] = false,
            ["required"] = Texts(_ruleSwitchRequiredKeys),
            ["properties"] = new JsonObject
            {
                ["id"] = PatternText("The identifier of the shared rule.", NonEmpty),
                ["enabled"] = new JsonObject { ["type"] = "boolean", ["description"] = "True to run the shared rule, false to switch it off for this repository." }
            }
        };
    }

    private static JsonArray AllTypes(string languageId, IReadOnlyList<ArtifactType> types)
    {
        var all = new JsonArray();

        foreach(var type in types)
        {
            all.Add(ConditionsOfType(languageId, type));
        }

        return all;
    }

    private static JsonObject ConditionsOfType(string languageId, ArtifactType type)
    {
        var chosen = new JsonObject
        {
            ["properties"] = new JsonObject { ["language"] = new JsonObject { ["const"] = languageId }, ["for"] = new JsonObject { ["const"] = type.Name } },
            ["required"] = Texts(_languageAndForKeys)
        };
        var then = new JsonObject
        {
            ["properties"] = new JsonObject { ["where"] = Reference(ConditionsName(type)), ["require"] = Reference(ConditionsName(type)) }
        };

        return new JsonObject { ["if"] = chosen, ["then"] = then };
    }

    private static JsonObject ConditionsDefinition(ArtifactType type)
    {
        var properties = new JsonObject();

        foreach(var property in type.Properties)
        {
            properties[property.Name] = PropertySchema(property);
        }

        return new JsonObject
        {
            ["type"] = "object",
            ["description"] = TypeDescription(type),
            ["additionalProperties"] = false,
            ["minProperties"] = 1,
            ["properties"] = properties
        };
    }

    private static string TypeDescription(ArtifactType type)
    {
        var description = type.Description;

        if(type.RuleVersion != null)
            description += " Rules for it need CommitFence " + type.RuleVersion + " or newer.";

        return description;
    }

    private static JsonObject PropertySchema(PropertyDescriptor property)
    {
        var description = property.Description;

        if(property.RuleVersion != null)
            description += " Needs CommitFence " + property.RuleVersion + " or newer.";

        switch(property.ValueType)
        {
            case PropertyValueType.Number:
                return Reference("integerCondition", description);
            case PropertyValueType.Boolean:
                return Reference("booleanCondition", description);
            default:
                return property.AllowedValues.Count == 0 ? Reference("textCondition", description) : TextCondition(property.AllowedValues, description);
        }
    }

    private static JsonObject IntegerCondition()
    {
        return new JsonObject
        {
            ["description"] = "A whole number to be equal to, a list of whole numbers (one of them), or a comparison.",
            ["anyOf"] = new JsonArray(Integer(), ListOf(Integer()), ComparisonObject(PropertyValueType.Number, null))
        };
    }

    private static JsonObject BooleanCondition()
    {
        return new JsonObject
        {
            ["type"] = new JsonArray("boolean", "array"),
            ["description"] = "true or false, or a list of them.",
            ["items"] = new JsonObject { ["type"] = "boolean" },
            ["minItems"] = 1
        };
    }

    private static JsonObject TextCondition(IReadOnlyList<string> allowed, string description = "A text to be equal to, a list of texts (one of them), or a comparison.")
    {
        return new JsonObject
        {
            ["description"] = description,
            ["anyOf"] = new JsonArray(Text(allowed), ListOf(Text(allowed)), ComparisonObject(PropertyValueType.Text, allowed))
        };
    }

    /// <summary>
    /// The object form of a condition, with one key for each comparison of the table that has one. A range is the one
    /// way two keys go together.
    /// </summary>
    private static JsonObject ComparisonObject(PropertyValueType type, IReadOnlyList<string> allowed)
    {
        var comparisons = RuleComparisons.For(type);
        var keys = new JsonObject();

        foreach(var comparison in comparisons)
        {
            var key = RuleComparisons.ObjectKey(comparison);

            if(key != null)
                keys[key] = OperandSchema(comparison, type, allowed);
        }

        var isRange = ContainsComparison(comparisons, Comparison.AtLeast) && ContainsComparison(comparisons, Comparison.AtMost);
        var comparisonObject = new JsonObject
        {
            ["type"] = "object",
            ["description"] = isRange ? "A comparison. atLeast and atMost together make a range; the others go alone." : "A comparison; one at a time.",
            ["additionalProperties"] = false,
            ["minProperties"] = 1,
            ["maxProperties"] = isRange ? 2 : 1,
            ["properties"] = keys
        };

        if(isRange)
        {
            comparisonObject["if"] = new JsonObject { ["minProperties"] = 2 };
            comparisonObject["then"] = new JsonObject { ["required"] = Texts(_rangeKeys) };
        }

        return comparisonObject;
    }

    private static JsonObject OperandSchema(Comparison comparison, PropertyValueType type, IReadOnlyList<string> allowed)
    {
        switch(comparison)
        {
            case Comparison.IsNot:
                return ValueOrList(type, allowed, "Is none of these.");
            case Comparison.AtLeast:
                return WithDescription(CreateOperandValue(type, allowed), "Is this or more.");
            case Comparison.AtMost:
                return WithDescription(CreateOperandValue(type, allowed), "Is this or fewer.");
            case Comparison.Matches:
                return WithDescription(CreatePatternValue(type), "Matches this pattern, where * stands for any text and ? for any one character.");
            default:
                throw new ArgumentOutOfRangeException(nameof(comparison));
        }
    }

    private static JsonObject CreateOperandValue(PropertyValueType type, IReadOnlyList<string> allowed)
    {
        if(type == PropertyValueType.Number)
            return Integer();

        return Text(allowed);
    }

    private static JsonObject CreatePatternValue(PropertyValueType type)
    {
        if(type == PropertyValueType.Number)
            return Integer();

        return Text(null);
    }

    private static bool ContainsComparison(IReadOnlyList<Comparison> comparisons, Comparison target)
    {
        foreach(var comparison in comparisons)
        {
            if(comparison == target)
                return true;
        }

        return false;
    }

    private static JsonObject WithDescription(JsonObject schema, string description)
    {
        schema["description"] = description;
        return schema;
    }

    private static JsonObject Integer()
    {
        return new JsonObject { ["type"] = "integer", ["minimum"] = SmallestInteger, ["maximum"] = LargestInteger };
    }

    private static JsonObject Text(IReadOnlyList<string> allowed)
    {
        var value = new JsonObject { ["type"] = "string" };

        if(allowed != null)
            value["enum"] = Texts(allowed);

        return value;
    }

    private static JsonObject ListOf(JsonObject item)
    {
        return new JsonObject { ["type"] = "array", ["items"] = item, ["minItems"] = 1 };
    }

    private static JsonObject ValueOrList(PropertyValueType type, IReadOnlyList<string> allowed, string description)
    {
        return new JsonObject { ["description"] = description, ["anyOf"] = new JsonArray(CreateOperandValue(type, allowed), ListOf(CreateOperandValue(type, allowed))) };
    }

    private static JsonObject StructureDefinition()
    {
        var modules = new JsonObject
        {
            ["type"] = "object",
            ["description"] = "Named groups of code. Each name maps to selectors written kind:pattern, with the kind namespace, project or folder, such as namespace:*.Domain.",
            ["propertyNames"] = new JsonObject { ["pattern"] = NonEmpty },
            ["additionalProperties"] = new JsonObject
            {
                ["type"] = "array",
                ["items"] = new JsonObject { ["type"] = "string", ["pattern"] = SelectorPattern }
            }
        };
        var directions = new JsonObject
        {
            ["type"] = "object",
            ["description"] = "Which modules may use which. Each direction is written from -> to, with the names of two different modules.",
            ["additionalProperties"] = false,
            ["properties"] = new JsonObject
            {
                ["allow"] = Pairs("The directions that are allowed."),
                ["forbid"] = Pairs("The directions that are forbidden."),
                ["noCycles"] = new JsonObject { ["type"] = "boolean", ["description"] = "Whether modules may not use each other in a circle." }
            }
        };

        return new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["properties"] = new JsonObject
            {
                ["modules"] = modules,
                ["directions"] = directions,
                ["references"] = RuleObjects("Rules about what each module may reference."),
                ["layout"] = RuleObjects("Rules about where each module's code is laid out.")
            }
        };
    }

    private static JsonObject Pairs(string description)
    {
        return new JsonObject
        {
            ["type"] = "array",
            ["description"] = description,
            ["items"] = new JsonObject { ["type"] = "string", ["pattern"] = DirectionPattern }
        };
    }

    private static JsonObject RuleObjects(string description)
    {
        var item = new JsonObject { ["type"] = "object", ["additionalProperties"] = Reference("noNulls") };

        return new JsonObject { ["type"] = "array", ["description"] = description, ["items"] = item };
    }

    /// <summary>Any JSON value except null, at any depth: the reader refuses a null wherever it stands.</summary>
    private static JsonObject NoNulls()
    {
        var scalar = new JsonObject { ["type"] = new JsonArray("string", "number", "boolean") };
        var list = new JsonObject { ["type"] = "array", ["items"] = Reference("noNulls") };
        var map = new JsonObject { ["type"] = "object", ["additionalProperties"] = Reference("noNulls") };

        return new JsonObject { ["description"] = "Any value except null.", ["anyOf"] = new JsonArray(scalar, list, map) };
    }

    private static JsonObject ConditionsKey(string description)
    {
        return new JsonObject { ["type"] = "object", ["description"] = description, ["minProperties"] = 1 };
    }

    private static JsonObject RequiredKey(string key)
    {
        return new JsonObject { ["required"] = Texts(new string[] { key }) };
    }

    private static JsonObject PatternText(string description, string pattern)
    {
        return new JsonObject { ["type"] = "string", ["description"] = description, ["pattern"] = pattern };
    }

    private static JsonObject Reference(string definition, string description = null)
    {
        var reference = new JsonObject();

        if(description != null)
            reference["description"] = description;

        reference["$ref"] = "#/$defs/" + definition;
        return reference;
    }

    private static string ConditionsName(ArtifactType type)
    {
        return "conditions-" + type.Name;
    }

    private static JsonArray StrictnessNames()
    {
        var names = new JsonArray();

        foreach(var preset in Enum.GetValues<StrictnessPreset>())
        {
            if(preset != StrictnessPreset.Custom)
                names.Add(Lower(preset));
        }

        return names;
    }

    private static JsonArray EffectNames()
    {
        var names = new JsonArray();

        foreach(var severity in Enum.GetValues<Severity>())
        {
            names.Add(Lower(severity));
        }

        names.Add("off");
        return names;
    }

    private static JsonArray SeverityNames()
    {
        var names = new JsonArray();

        foreach(var severity in Enum.GetValues<Severity>())
        {
            names.Add(Lower(severity));
        }

        return names;
    }

    private static JsonArray TypeNames(IReadOnlyList<ArtifactType> types)
    {
        var names = new JsonArray();

        foreach(var type in types)
        {
            names.Add(type.Name);
        }

        return names;
    }

    private static JsonArray TypeDescriptions(IReadOnlyList<ArtifactType> types)
    {
        var descriptions = new JsonArray();

        foreach(var type in types)
        {
            descriptions.Add(TypeDescription(type));
        }

        return descriptions;
    }

    private static JsonArray Texts(IEnumerable<string> values)
    {
        var array = new JsonArray();

        foreach(var value in values)
        {
            array.Add(value);
        }

        return array;
    }

    private static string Lower<T>(T value)
        where T : struct, Enum
    {
        return value.ToString().ToLowerInvariant();
    }
}