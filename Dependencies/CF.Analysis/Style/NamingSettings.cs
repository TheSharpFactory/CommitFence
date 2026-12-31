using System;
using System.Collections.Generic;
using System.Globalization;

namespace CF.Analysis.Style;

/// <summary>
/// Puts the naming rules of an .editorconfig together from the lines that apply to a source file. A rule names a group of
/// declarations and a style, each described by lines of its own.
/// </summary>
/// <remarks>
/// Only a rule with all its parts is used. The SDK has rules of its own for a file without any, and lets a rule whose group
/// is not described cover every declaration. Neither is done here, as nobody asked for those names to be checked.
/// </remarks>
internal static class NamingSettings
{
    /// <summary>The ID every naming rule reports under.</summary>
    public static string Id { get; } = "IDE1006";

    /// <summary>How the key of a line about a rule begins.</summary>
    public static string RulePrefix { get; } = "dotnet_naming_rule.";

    /// <summary>How the key of a line about a group of declarations begins.</summary>
    public static string GroupPrefix { get; } = "dotnet_naming_symbols.";

    /// <summary>How the key of a line about a style begins.</summary>
    public static string StylePrefix { get; } = "dotnet_naming_style.";

    private static string StyleReference { get; } = ".style";

    /// <summary>
    /// Whether a key is one of a naming rule, a group or a style.
    /// </summary>
    public static bool IsNamingKey(string key)
    {
        return key.StartsWith(RulePrefix, StringComparison.OrdinalIgnoreCase)
            || key.StartsWith(GroupPrefix, StringComparison.OrdinalIgnoreCase)
            || key.StartsWith(StylePrefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The complete rules, in no special order.
    /// </summary>
    /// <param name="settings">The naming lines that apply, by their key. The keys have to be compared ignoring case.</param>
    /// <param name="severity">The line that sets one severity for all the rules, or null when each has its own.</param>
    /// <returns>
    /// The rules, the ones that are turned off included, since no other rule takes over from them. Empty when none reports.
    /// </returns>
    public static IReadOnlyList<NamingRule> Read(IReadOnlyDictionary<string, StyleSetting> settings, StyleSetting severity)
    {
        var rules = new List<NamingRule>();
        var isAnyOn = false;

        foreach(var setting in settings.Values)
        {
            if(!TryReadRuleName(setting.Key, out var name))
                continue;

            var rule = RuleOf(settings, name, severity);

            if(rule == null)
                continue;

            rules.Add(rule);
            isAnyOn = isAnyOn || rule.Option != null;
        }

        if(!isAnyOn)
            return Array.Empty<NamingRule>();

        return rules.ToArray();
    }

    /// <summary>
    /// The name of a rule, from the key of the line that gives the rule its style. Each complete rule has one such line.
    /// </summary>
    private static bool TryReadRuleName(string key, out string name)
    {
        name = null;

        if(!key.StartsWith(RulePrefix, StringComparison.OrdinalIgnoreCase) || !key.EndsWith(StyleReference, StringComparison.OrdinalIgnoreCase))
            return false;

        var length = key.Length - RulePrefix.Length - StyleReference.Length;

        if(length <= 0)
            return false;

        var written = key.AsSpan(RulePrefix.Length, length);

        // a key has three parts, so a name has no dot
        if(written.Contains('.'))
            return false;

        name = written.ToString();

        return true;
    }

    /// <summary>
    /// The rule of a name, or null when a part of it is missing or cannot be used.
    /// </summary>
    private static NamingRule RuleOf(IReadOnlyDictionary<string, StyleSetting> settings, string name, StyleSetting severity)
    {
        var key = RulePrefix + name;
        var style = settings.GetValueOrDefault(key + StyleReference);
        var symbols = settings.GetValueOrDefault(key + ".symbols");
        var own = settings.GetValueOrDefault(key + ".severity");

        if(style == null || symbols == null || own == null)
            return null;

        var group = GroupOf(settings, symbols.Value);
        var convention = ConventionOf(settings, style.Value);

        if(group == null || convention == null)
            return null;

        return new NamingRule
        {
            Name = name,
            Priority = PriorityOf(settings, key),
            Group = group,
            Convention = convention,
            Option = OptionOf(style, own, severity)
        };
    }

    /// <summary>
    /// The group of a name, or null when no line describes it.
    /// </summary>
    private static NamingGroup GroupOf(IReadOnlyDictionary<string, StyleSetting> settings, string name)
    {
        var key = GroupPrefix + name;
        var kinds = ValueOf(settings, key + ".applicable_kinds");
        var access = ValueOf(settings, key + ".applicable_accessibilities");
        var modifiers = ValueOf(settings, key + ".required_modifiers");

        if(kinds == null && access == null && modifiers == null)
            return null;

        return NamingGroup.Parse(kinds, access, modifiers);
    }

    /// <summary>
    /// The style of a name, or null when no line gives it a capitalization that is known. "unset" is a text like any other
    /// here, as it is for the SDK: only an empty value takes a prefix away.
    /// </summary>
    private static NamingConvention ConventionOf(IReadOnlyDictionary<string, StyleSetting> settings, string name)
    {
        var key = StylePrefix + name;

        return NamingConvention.Parse(
            ValueOf(settings, key + ".required_prefix"),
            ValueOf(settings, key + ".required_suffix"),
            ValueOf(settings, key + ".word_separator"),
            ValueOf(settings, key + ".capitalization"));
    }

    private static int PriorityOf(IReadOnlyDictionary<string, StyleSetting> settings, string key)
    {
        return int.TryParse(ValueOf(settings, key + ".priority"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var priority) ? priority : 0;
    }

    /// <summary>
    /// The check with its severity, or null when the rule reports nothing. "none" as the rule's own severity turns it off
    /// whatever else is set. Any other word leaves it to the line for all the rules, and without one a word that does not
    /// report, a misspelled one included, hides what the rule finds.
    /// </summary>
    private static StyleOption OptionOf(StyleSetting style, StyleSetting own, StyleSetting severity)
    {
        if(string.CompareOrdinal(own.Value, "none") == 0)
            return null;

        var source = severity == null ? own : severity;
        var word = severity == null ? own.Value : severity.Value.ToLowerInvariant();

        if(!EditorConfigStyle.IsReported(word))
            return null;

        return new StyleOption
        {
            Id = Id,
            Choice = StylePreference.Naming,
            Severity = word,
            Preference = style,
            SeveritySource = source
        };
    }

    private static string ValueOf(IReadOnlyDictionary<string, StyleSetting> settings, string key)
    {
        return settings.TryGetValue(key, out var setting) ? setting.Value : null;
    }
}