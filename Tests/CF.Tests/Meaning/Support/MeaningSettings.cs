using System.Collections.Generic;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// The rules of the team that need to know what the code refers to, as the tests write them into a settings file.
/// </summary>
internal static class MeaningSettings
{
    public static string MethodAccessRule { get; } = /*lang=json,strict*/ """
        {
            "id": "TEAM011",
            "language": "csharp",
            "for": "method",
            "severity": "block",
            "title": "Only public and private methods inside an internal class",
            "where": { "containingType": "class", "containingTypeDeclaredAccess": "internal", "isOverride": false },
            "require": { "declaredAccess": ["public", "private"] }
        }
        """;

    public static string ClockRule { get; } = /*lang=json,strict*/ """
        {
            "id": "TEAM012",
            "language": "csharp",
            "for": "usage",
            "severity": "block",
            "title": "Use IClock, not DateTime.Now",
            "where": { "target": "System.DateTime.Now" },
            "forbid": true
        }
        """;

    public static string FileApiRule { get; } = /*lang=json,strict*/ """
        {
            "id": "TEAM013",
            "language": "csharp",
            "for": "usage",
            "severity": "block",
            "title": "Core uses no file API",
            "where": { "targetType": ["System.IO.File"] },
            "forbid": true,
            "paths": [ "Core/**" ]
        }
        """;

    public static string Rules(params string[] rules)
    {
        return "{ \"rules\": [ " + string.Join(", ", rules) + " ] }";
    }

    /// <summary>
    /// A settings file with layer directions only: the modules as written ("kind:pattern" per module), and the allowed
    /// directions.
    /// </summary>
    public static string Layers(IReadOnlyDictionary<string, string[]> modules, params string[] allowed)
    {
        var listed = new List<string>(modules.Count);

        foreach(var module in modules)
        {
            listed.Add($"\"{module.Key}\": [ {Quoted(module.Value)} ]");
        }

        return "{ \"structure\": { \"modules\": { " + string.Join(", ", listed) + " }, \"directions\": { \"allow\": [ " + Quoted(allowed) + " ] } } }";
    }

    private static string Quoted(string[] values)
    {
        var quoted = new List<string>(values.Length);

        foreach(var value in values)
        {
            quoted.Add($"\"{value}\"");
        }

        return string.Join(", ", quoted);
    }
}