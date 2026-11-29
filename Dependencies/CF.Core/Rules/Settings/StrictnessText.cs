namespace CF.Core.Rules.Settings;

/// <summary>The keys and effects of a custom strictness mapping in settings.</summary>
internal static class StrictnessText
{
    public static string Error { get; } = "error";

    public static string Warning { get; } = "warning";

    public static string Suggestion { get; } = "suggestion";

    public static string Block { get; } = "block";

    public static string Warn { get; } = "warn";

    public static string Off { get; } = "off";
}