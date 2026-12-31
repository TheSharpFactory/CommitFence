using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Style;

/// <summary>
/// Reads what a chain of .editorconfig files says about the style checks for a source file, the way the SDK's analyzers
/// read it. Nothing is read from disk.
/// </summary>
/// <remarks>
/// The compiler's parser does not tell where a value came from. So each section line whose key can decide a check is
/// given to it with a mark in front of that key, which names the file, the section and the line: the compiler's section
/// matching then hands back each line that applies, not just the last one. The other section lines are left out. The
/// caller gives the files of one folder's chain, outermost first, none from above the repository's folder. A file that
/// says root = true discards the ones before it.
/// </remarks>
internal sealed class EditorConfigStyle
{
    private static string Marker { get; } = "cf.";
    private static string BlankLinesKey { get; } = "dotnet_style_allow_multiple_blank_lines_experimental";
    private static string NamespaceKey { get; } = "csharp_style_namespace_declarations";
    private static string UsingKey { get; } = "csharp_using_directive_placement";
    private static string ModifiersKey { get; } = "csharp_preferred_modifier_order";
    private static string MethodBodiesKey { get; } = "csharp_style_expression_bodied_methods";
    private static string ConstructorBodiesKey { get; } = "csharp_style_expression_bodied_constructors";
    private static string OperatorBodiesKey { get; } = "csharp_style_expression_bodied_operators";
    private static string LocalFunctionBodiesKey { get; } = "csharp_style_expression_bodied_local_functions";
    private static string PropertyBodiesKey { get; } = "csharp_style_expression_bodied_properties";
    private static string IndexerBodiesKey { get; } = "csharp_style_expression_bodied_indexers";
    private static string AccessorBodiesKey { get; } = "csharp_style_expression_bodied_accessors";
    private static string LambdaBodiesKey { get; } = "csharp_style_expression_bodied_lambdas";
    private static string BlankLinesId { get; } = "IDE2000";
    private static string BlockNamespaceId { get; } = "IDE0160";
    private static string FileNamespaceId { get; } = "IDE0161";
    private static string UsingId { get; } = "IDE0065";
    private static string ModifiersId { get; } = "IDE0036";
    private static string ConstructorBodyId { get; } = "IDE0021";
    private static string MethodBodyId { get; } = "IDE0022";
    private static string ConversionBodyId { get; } = "IDE0023";
    private static string OperatorBodyId { get; } = "IDE0024";
    private static string PropertyBodyId { get; } = "IDE0025";
    private static string IndexerBodyId { get; } = "IDE0026";
    private static string AccessorBodyId { get; } = "IDE0027";
    private static string LambdaBodyId { get; } = "IDE0053";
    private static string LocalFunctionBodyId { get; } = "IDE0061";
    private static string CategoryKey { get; } = "dotnet_analyzer_diagnostic.category-Style.severity";
    private static string GeneralKey { get; } = "dotnet_analyzer_diagnostic.severity";
    private static string GeneratedKey { get; } = "generated_code";
    private static string PreambleConfig { get; } = "/preamble/.editorconfig";
    private static string PreambleSource { get; } = "/preamble/source.cs";
    private static string Unset { get; } = "unset";

    /// <summary>The keys that can decide a check, or how they begin where the file chooses the rest.</summary>
    private static string[] Keys { get; } = new string[]
    {
        BlankLinesKey,
        NamespaceKey,
        UsingKey,
        ModifiersKey,
        MethodBodiesKey,
        ConstructorBodiesKey,
        OperatorBodiesKey,
        LocalFunctionBodiesKey,
        PropertyBodiesKey,
        IndexerBodiesKey,
        AccessorBodiesKey,
        LambdaBodiesKey,
        SeverityKeyOf(BlankLinesId),
        SeverityKeyOf(BlockNamespaceId),
        SeverityKeyOf(FileNamespaceId),
        SeverityKeyOf(UsingId),
        SeverityKeyOf(ModifiersId),
        SeverityKeyOf(ConstructorBodyId),
        SeverityKeyOf(MethodBodyId),
        SeverityKeyOf(ConversionBodyId),
        SeverityKeyOf(OperatorBodyId),
        SeverityKeyOf(PropertyBodyId),
        SeverityKeyOf(IndexerBodyId),
        SeverityKeyOf(AccessorBodyId),
        SeverityKeyOf(LambdaBodyId),
        SeverityKeyOf(LocalFunctionBodyId),
        NamingSettings.RulePrefix,
        NamingSettings.GroupPrefix,
        NamingSettings.StylePrefix,
        SeverityKeyOf(NamingSettings.Id),
        CategoryKey,
        GeneralKey,
        GeneratedKey
    };

    private readonly IReadOnlyList<ProjectFileText> _configs;
    private readonly List<TextLineCollection> _lines = new List<TextLineCollection>();
    private readonly AnalyzerConfigSet _set;

    // by the list as the preference writes it: most files of a repository share one
    private readonly Dictionary<string, ModifierOrder> _orders = new Dictionary<string, ModifierOrder>(StringComparer.Ordinal);

    // the naming rules of the last file that had any, with the lines they were read from: most files share them
    private Dictionary<string, MarkedSetting> _namingLines = new Dictionary<string, MarkedSetting>(StringComparer.OrdinalIgnoreCase);
    private StyleSetting _namingSeverity;
    private IReadOnlyList<NamingRule> _naming = Array.Empty<NamingRule>();

    public EditorConfigStyle(IReadOnlyList<ProjectFileText> configs)
    {
        var marked = new List<AnalyzerConfig>();

        _configs = configs;

        for(var i = 0; i < configs.Count; i++)
        {
            var lines = SourceText.From(configs[i].Text).Lines;

            _lines.Add(lines);
            marked.Add(AnalyzerConfig.Parse(Mark(lines, i), configs[i].Path));
        }

        _set = AnalyzerConfigSet.Create(marked);
    }

    /// <summary>
    /// Whether the file says, ahead of its first section, that no file above it applies.
    /// </summary>
    public static bool IsRoot(string text)
    {
        var preamble = new StringBuilder("[*]\n");

        foreach(var line in SourceText.From(text).Lines)
        {
            var content = line.ToString();

            if(TryReadSection(content, out _))
                break;

            preamble.Append(content).Append('\n');
        }

        var config = AnalyzerConfig.Parse(preamble.ToString(), PreambleConfig);
        var set = AnalyzerConfigSet.Create(new AnalyzerConfig[] { config });
        var options = set.GetOptionsForSourcePath(PreambleSource).AnalyzerOptions;

        return options.TryGetValue("root", out var root) && Is(root, "true");
    }

    /// <summary>
    /// The checks for a source file. All are off for a file that a "generated_code = true" line covers, whatever the
    /// other lines say. A check without a preference is off, whatever severity is set for it.
    /// </summary>
    /// <param name="absoluteSourcePath">The file's full path, spelled as the paths of the .editorconfig files are.</param>
    /// <exception cref="AnalysisNotReadyException">A line that decides a check has a value that cannot be read.</exception>
    public StyleOptions ForFile(string absoluteSourcePath)
    {
        var lines = LinesFor(absoluteSourcePath);

        // ahead of the preferences: nothing of a generated file is checked, so a misspelled value does not matter there
        if(IsMarkedGenerated(lines))
            return StyleOptions.AllOff;

        return new StyleOptions
        {
            MultipleBlankLines = MultipleBlankLines(lines),
            NamespaceDeclaration = NamespaceDeclaration(lines),
            UsingPlacement = UsingPlacement(lines),
            ModifierOrder = Modifiers(lines),
            Bodies = Bodies(lines),
            Naming = Naming(lines)
        };
    }

    /// <summary>
    /// As for the compiler, only a value that reads as true or false counts. Neither the file's name nor its text is
    /// looked at.
    /// </summary>
    private static bool IsMarkedGenerated(Dictionary<string, List<MarkedSetting>> lines)
    {
        var line = Last(lines, GeneratedKey);

        return line != null && bool.TryParse(line.Value, out var generated) && generated;
    }

    private StyleOption MultipleBlankLines(Dictionary<string, List<MarkedSetting>> lines)
    {
        var preference = PreferenceOf(lines, BlankLinesKey);

        if(preference == null)
            return null;

        if(!bool.TryParse(ValueOf(preference), out var allowed))
            throw Unreadable(preference);

        if(allowed)
            return null;

        return OptionOf(lines, preference, StylePreference.NoMultipleBlankLines, null);
    }

    private StyleOption NamespaceDeclaration(Dictionary<string, List<MarkedSetting>> lines)
    {
        var preference = PreferenceOf(lines, NamespaceKey);

        if(preference == null)
            return null;

        var value = ValueOf(preference);

        if(value.SequenceEqual("file_scoped"))
            return OptionOf(lines, preference, StylePreference.FileScopedNamespace, null);

        if(value.SequenceEqual("block_scoped"))
            return OptionOf(lines, preference, StylePreference.BlockScopedNamespace, null);

        throw Unreadable(preference);
    }

    private StyleOption UsingPlacement(Dictionary<string, List<MarkedSetting>> lines)
    {
        var preference = PreferenceOf(lines, UsingKey);

        if(preference == null)
            return null;

        var value = ValueOf(preference);

        if(value.SequenceEqual("outside_namespace"))
            return OptionOf(lines, preference, StylePreference.UsingsOutsideNamespace, null);

        if(value.SequenceEqual("inside_namespace"))
            return OptionOf(lines, preference, StylePreference.UsingsInsideNamespace, null);

        if(value.SequenceEqual("outside_namespace_ignoring_aliases"))
            return OptionOf(lines, preference, StylePreference.UsingsOutsideNamespaceIgnoringAliases, null);

        throw Unreadable(preference);
    }

    private StyleOption Modifiers(Dictionary<string, List<MarkedSetting>> lines)
    {
        var preference = PreferenceOf(lines, ModifiersKey);

        if(preference == null)
            return null;

        return OptionOf(lines, preference, StylePreference.ModifiersInOrder, OrderOf(preference));
    }

    private ModifierOrder OrderOf(StyleSetting preference)
    {
        var list = ValueOf(preference).ToString();

        if(_orders.TryGetValue(list, out var order))
            return order;

        order = ModifierOrder.Read(list);

        if(order == null)
            throw Unreadable(preference);

        _orders.Add(list, order);

        return order;
    }

    private BodyOptions Bodies(Dictionary<string, List<MarkedSetting>> lines)
    {
        var operators = SettingOf(lines, OperatorBodiesKey);
        var properties = SettingOf(lines, PropertyBodiesKey);
        var indexers = SettingOf(lines, IndexerBodiesKey);
        var propertyBodies = BodyOptionOf(lines, properties, PropertyBodyId);
        var indexerBodies = BodyOptionOf(lines, indexers, IndexerBodyId);
        var accessorBodies = BodyOptionOf(lines, SettingOf(lines, AccessorBodiesKey), AccessorBodyId);

        var bodies = new BodyOptions
        {
            Methods = BodyOptionOf(lines, SettingOf(lines, MethodBodiesKey), MethodBodyId),
            Constructors = BodyOptionOf(lines, SettingOf(lines, ConstructorBodiesKey), ConstructorBodyId),
            Conversions = BodyOptionOf(lines, operators, ConversionBodyId),
            Operators = BodyOptionOf(lines, operators, OperatorBodyId),
            LocalFunctions = BodyOptionOf(lines, SettingOf(lines, LocalFunctionBodiesKey), LocalFunctionBodyId),
            Properties = propertyBodies,
            Indexers = indexerBodies,
            Accessors = accessorBodies,
            Lambdas = LambdaBodies(lines),
            PropertyPriority = PriorityOf(accessorBodies, propertyBodies, properties),
            IndexerPriority = PriorityOf(accessorBodies, indexerBodies, indexers)
        };

        return bodies.AreAllOff ? BodyOptions.AllOff : bodies;
    }

    /// <summary>
    /// Unlike the other checks, the SDK's check of lambdas is on only when the preference's own suffix reports. A
    /// severity line can then change what it reports as, or turn it off.
    /// </summary>
    private StyleOption LambdaBodies(Dictionary<string, List<MarkedSetting>> lines)
    {
        var preference = SettingOf(lines, LambdaBodiesKey);

        if(preference == null)
            return null;

        var suffix = SuffixOf(preference);

        // a word that is no severity goes on, to be told unless the check is off
        if(suffix == null || (IsSuffix(suffix) && !IsReported(suffix)))
            return null;

        return BodyOptionOf(lines, preference, LambdaBodyId);
    }

    /// <summary>
    /// A body check with its severity, or null when it reports nothing. The preference is read only when it reports.
    /// </summary>
    private StyleOption BodyOptionOf(Dictionary<string, List<MarkedSetting>> lines, StyleSetting preference, string id)
    {
        if(preference == null)
            return null;

        var source = SeveritySourceOf(lines, preference, id);

        if(source == null)
            return null;

        if(!TryReadBody(preference, out var choice))
            throw Unreadable(preference);

        return new StyleOption
        {
            Id = id,
            Choice = choice,
            HasVisibleSuffix = IsReported(SuffixOf(preference)),
            Severity = SeverityOf(source, preference),
            Preference = preference,
            SeveritySource = source
        };
    }

    /// <summary>
    /// What a property or indexer preference still asks for when its own check is turned off, or null when that does not
    /// matter. The SDK leaves a getter alone when the member's preference would convert the member, even if a severity
    /// line keeps the member's check from reporting. A preference without a visible suffix does not count.
    /// </summary>
    private static StylePreference? PriorityOf(StyleOption accessors, StyleOption member, StyleSetting preference)
    {
        if(accessors == null || member != null || preference == null)
            return null;

        // a check that is off does not need a value that can be read
        if(!IsReported(SuffixOf(preference)) || !TryReadBody(preference, out var choice))
            return null;

        return choice;
    }

    private static bool TryReadBody(StyleSetting preference, out StylePreference choice)
    {
        var value = ValueOf(preference);

        choice = StylePreference.BlockBody;

        if(value.SequenceEqual("when_on_single_line"))
        {
            choice = StylePreference.SingleLineExpressionBody;

            return true;
        }

        if(!bool.TryParse(value, out var expression))
            return false;

        if(expression)
            choice = StylePreference.ExpressionBody;

        return true;
    }

    /// <summary>
    /// The naming rules. A file without a naming line needs no severity for them, so a misspelled one does not matter there.
    /// </summary>
    /// <exception cref="AnalysisNotReadyException">The severity set for all the rules is not one.</exception>
    private IReadOnlyList<NamingRule> Naming(Dictionary<string, List<MarkedSetting>> lines)
    {
        var count = 0;

        foreach(var key in lines.Keys)
        {
            if(NamingSettings.IsNamingKey(key))
                count++;
        }

        if(count == 0)
            return Array.Empty<NamingRule>();

        var severity = SeverityLineOf(lines, NamingSettings.Id);

        if(count != _namingLines.Count || !IsSameLine(severity, _namingSeverity) || !HasLastNamingLines(lines))
            ReadNaming(lines, severity);

        return _naming;
    }

    /// <summary>
    /// Whether every naming line that counts is the one the last rules were read from. The files do not change, so the same
    /// line has the same value.
    /// </summary>
    private bool HasLastNamingLines(Dictionary<string, List<MarkedSetting>> lines)
    {
        foreach(var pair in lines)
        {
            if(!NamingSettings.IsNamingKey(pair.Key))
                continue;

            var line = Last(lines, pair.Key);

            if(!_namingLines.TryGetValue(pair.Key, out var last))
                return false;

            if(line.Config != last.Config || line.HeaderLine != last.HeaderLine || line.Line != last.Line)
                return false;
        }

        return true;
    }

    private void ReadNaming(Dictionary<string, List<MarkedSetting>> lines, StyleSetting severity)
    {
        var namingLines = new Dictionary<string, MarkedSetting>(StringComparer.OrdinalIgnoreCase);
        var settings = new Dictionary<string, StyleSetting>(StringComparer.OrdinalIgnoreCase);

        foreach(var key in lines.Keys)
        {
            if(!NamingSettings.IsNamingKey(key))
                continue;

            var line = Last(lines, key);

            namingLines.Add(key, line);
            settings.Add(key, Setting(line, WrittenKey(line, key.Length)));
        }

        _naming = NamingSettings.Read(settings, severity);
        _namingLines = namingLines;
        _namingSeverity = severity;
    }

    /// <summary>
    /// The key as the file spells it, since the compiler's parser gives it in lower case, of the same length.
    /// </summary>
    private string WrittenKey(MarkedSetting line, int length)
    {
        return _lines[line.Config][line.Line].ToString().AsSpan().TrimStart().Slice(0, length).ToString();
    }

    private static bool IsSameLine(StyleSetting left, StyleSetting right)
    {
        if(left == null || right == null)
            return left == right;

        return left.Line == right.Line && string.CompareOrdinal(left.File, right.File) == 0 && string.CompareOrdinal(left.Value, right.Value) == 0;
    }

    /// <summary>
    /// The line of a preference that applies, or null when there is none or it is unset.
    /// </summary>
    /// <exception cref="AnalysisNotReadyException">The word behind its colon is not a severity.</exception>
    private StyleSetting PreferenceOf(Dictionary<string, List<MarkedSetting>> lines, string key)
    {
        var preference = SettingOf(lines, key);

        if(preference != null && !IsSuffix(SuffixOf(preference)))
            throw Unreadable(preference);

        return preference;
    }

    private StyleSetting SettingOf(Dictionary<string, List<MarkedSetting>> lines, string key)
    {
        var line = Last(lines, key);

        return Sets(line) ? Setting(line, key) : null;
    }

    private static ReadOnlySpan<char> ValueOf(StyleSetting preference)
    {
        var value = preference.Value.AsSpan();
        var colon = value.IndexOf(':');

        return colon < 0 ? value : value.Slice(0, colon).Trim();
    }

    /// <summary>
    /// The word behind the preference's colon, or null without a colon.
    /// </summary>
    private static string SuffixOf(StyleSetting preference)
    {
        var value = preference.Value.AsSpan();
        var colon = value.IndexOf(':');

        return colon < 0 ? null : value.Slice(colon + 1).Trim().ToString();
    }

    /// <summary>
    /// Whether the word behind a preference's colon, if there is one, is a severity. The compiler reads it in lower case
    /// only.
    /// </summary>
    private static bool IsSuffix(string suffix)
    {
        return suffix == null || IsSeverity(suffix, StringComparison.Ordinal);
    }

    /// <summary>
    /// The check with its severity, or null when that reports nothing.
    /// </summary>
    private StyleOption OptionOf(Dictionary<string, List<MarkedSetting>> lines, StyleSetting preference, StylePreference choice, ModifierOrder order)
    {
        var id = IdOf(choice);
        var source = SeveritySourceOf(lines, preference, id);

        if(source == null)
            return null;

        return new StyleOption
        {
            Id = id,
            Choice = choice,
            Order = order,
            HasVisibleSuffix = IsReported(SuffixOf(preference)),
            Severity = SeverityOf(source, preference),
            Preference = preference,
            SeveritySource = source
        };
    }

    /// <summary>
    /// The line that sets the check's severity, which is the preference itself when its suffix does, or null when the
    /// check reports nothing.
    /// </summary>
    /// <exception cref="AnalysisNotReadyException">The severity, or the suffix of a check that is on, is not one.</exception>
    private StyleSetting SeveritySourceOf(Dictionary<string, List<MarkedSetting>> lines, StyleSetting preference, string id)
    {
        var suffix = SuffixOf(preference);

        // "none" behind the colon turns the check off, whatever else sets a severity
        if(string.CompareOrdinal(suffix, "none") == 0)
            return null;

        var line = SeverityLineOf(lines, id);

        // "none", "silent" and "refactoring" report nothing
        if(line != null && !IsReported(line.Value.ToLowerInvariant()))
            return null;

        if(!IsSuffix(suffix))
            throw Unreadable(preference);

        if(line != null)
            return line;

        return IsReported(suffix) ? preference : null;
    }

    private static string SeverityOf(StyleSetting source, StyleSetting preference)
    {
        return ReferenceEquals(source, preference) ? SuffixOf(preference) : source.Value.ToLowerInvariant();
    }

    private static string IdOf(StylePreference choice)
    {
        switch(choice)
        {
            case StylePreference.NoMultipleBlankLines:
                return BlankLinesId;
            case StylePreference.BlockScopedNamespace:
                return BlockNamespaceId;
            case StylePreference.FileScopedNamespace:
                return FileNamespaceId;
            case StylePreference.UsingsInsideNamespace:
            case StylePreference.UsingsOutsideNamespace:
            case StylePreference.UsingsOutsideNamespaceIgnoringAliases:
                return UsingId;
            case StylePreference.ModifiersInOrder:
                return ModifiersId;
            default:
                throw new ArgumentOutOfRangeException(nameof(choice), choice, null);
        }
    }

    /// <summary>
    /// The first of the rule's own line, the Style line and the line for all analyzers that sets a severity, or null
    /// when the severity is left to the preference.
    /// </summary>
    private StyleSetting SeverityLineOf(Dictionary<string, List<MarkedSetting>> lines, string id)
    {
        var key = SeverityKeyOf(id);
        var line = SetByLastSection(lines, key);

        if(!Sets(line))
        {
            key = CategoryKey;
            line = Last(lines, key);
        }

        if(!Sets(line))
        {
            key = GeneralKey;
            line = Last(lines, key);
        }

        // "default" ends the search
        if(!Sets(line) || Is(line.Value, "default"))
            return null;

        var setting = Setting(line, key);

        if(!IsSeverity(line.Value, StringComparison.OrdinalIgnoreCase))
            throw Unreadable(setting);

        return setting;
    }

    private static string SeverityKeyOf(string id)
    {
        return "dotnet_diagnostic." + id + ".severity";
    }

    private static bool Sets(MarkedSetting line)
    {
        return line != null && !Is(line.Value, Unset);
    }

    /// <summary>
    /// Whether a severity in lower case shows what a check finds.
    /// </summary>
    public static bool IsReported(string word)
    {
        return string.CompareOrdinal(word, "error") == 0
            || string.CompareOrdinal(word, "warning") == 0
            || string.CompareOrdinal(word, "suggestion") == 0;
    }

    /// <summary>
    /// The compiler skips an "unset" severity of a rule's own line, so an earlier section's severity stays. Within one
    /// section the last line is the one it sets.
    /// </summary>
    private static MarkedSetting SetByLastSection(Dictionary<string, List<MarkedSetting>> linesByKey, string key)
    {
        var held = (MarkedSetting)null;

        if(!linesByKey.TryGetValue(key, out var lines))
            return null;

        for(var i = 0; i < lines.Count; i++)
        {
            var next = i + 1;

            if(next < lines.Count && lines[next].Config == lines[i].Config && lines[next].HeaderLine == lines[i].HeaderLine)
                continue;

            if(Sets(lines[i]))
                held = lines[i];
        }

        return held;
    }

    private static MarkedSetting Last(Dictionary<string, List<MarkedSetting>> linesByKey, string key)
    {
        return linesByKey.TryGetValue(key, out var lines) ? lines[lines.Count - 1] : null;
    }

    /// <summary>
    /// The marked lines that apply to a source file, by their key, each list in the order the lines apply.
    /// </summary>
    private Dictionary<string, List<MarkedSetting>> LinesFor(string absoluteSourcePath)
    {
        var linesByKey = new Dictionary<string, List<MarkedSetting>>(StringComparer.OrdinalIgnoreCase);

        // a marked key reads cf.<file>.<header line>.<line>.<key>
        foreach(var pair in _set.GetOptionsForSourcePath(absoluteSourcePath).AnalyzerOptions)
        {
            var rest = pair.Key.AsSpan();

            if(!rest.StartsWith(Marker, StringComparison.Ordinal))
                continue;

            rest = rest.Slice(Marker.Length);

            if(!TryTakeNumber(ref rest, out var config) || !TryTakeNumber(ref rest, out var header) || !TryTakeNumber(ref rest, out var line))
                continue;

            var key = rest.ToString();

            if(!linesByKey.TryGetValue(key, out var lines))
            {
                lines = new List<MarkedSetting>();
                linesByKey.Add(key, lines);
            }

            lines.Add(new MarkedSetting(config, header, line, pair.Value));
        }

        foreach(var lines in linesByKey.Values)
        {
            lines.Sort(MarkedSetting.Order);
        }

        return linesByKey;
    }

    private static bool TryTakeNumber(ref ReadOnlySpan<char> rest, out int number)
    {
        number = 0;
        var dot = rest.IndexOf('.');

        if(dot < 0 || !int.TryParse(rest.Slice(0, dot), NumberStyles.None, CultureInfo.InvariantCulture, out number))
            return false;

        rest = rest.Slice(dot + 1);

        return true;
    }

    private static string Mark(TextLineCollection lines, int config)
    {
        var marked = new StringBuilder();
        var header = -1;

        for(var i = 0; i < lines.Count; i++)
        {
            var content = lines[i].ToString();
            var start = content.Length - content.AsSpan().TrimStart().Length;

            if(TryReadSection(content, out _))
            {
                header = i;
            }
            else if(header >= 0 && MayDecide(content.AsSpan(start)))
            {
                var mark = string.Create(CultureInfo.InvariantCulture, $"{Marker}{config}.{header}.{i}.");

                content = content.Insert(start, mark);
            }
            else if(header >= 0)
            {
                content = string.Empty;
            }

            marked.Append(content).Append('\n');
        }

        return marked.ToString();
    }

    /// <summary>
    /// Whether a line begins like one of the keys the checks read. The compiler's parser still reads its key and value.
    /// </summary>
    private static bool MayDecide(ReadOnlySpan<char> line)
    {
        foreach(var key in Keys)
        {
            if(line.StartsWith(key, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// A section header as the compiler's parser takes one: nothing but a comment may follow its closing bracket.
    /// </summary>
    private static bool TryReadSection(string content, out string name)
    {
        var line = content.AsSpan().Trim();
        var closing = -1;
        var end = 1;

        name = null;

        if(line.IsEmpty || line[0] != '[')
            return false;

        while(end < line.Length && ((line[end] != '#' && line[end] != ';') || line[end - 1] == '\\'))
        {
            if(line[end] == ']')
                closing = end;

            end++;
        }

        if(closing <= 1 || !line.Slice(closing + 1, end - closing - 1).IsWhiteSpace())
            return false;

        name = line.Slice(1, closing - 1).ToString();

        return true;
    }

    private static bool Is(string value, string word)
    {
        return string.Equals(value, word, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSeverity(string word, StringComparison comparison)
    {
        return string.Equals(word, "none", comparison)
            || string.Equals(word, "silent", comparison)
            || string.Equals(word, "refactoring", comparison)
            || string.Equals(word, "suggestion", comparison)
            || string.Equals(word, "warning", comparison)
            || string.Equals(word, "error", comparison);
    }

    private StyleSetting Setting(MarkedSetting line, string key)
    {
        TryReadSection(_lines[line.Config][line.HeaderLine].ToString(), out var section);

        return new StyleSetting { File = _configs[line.Config].Path, Section = section, Key = key, Value = line.Value, Line = line.Line + 1 };
    }

    private static AnalysisNotReadyException Unreadable(StyleSetting setting)
    {
        var message = string.Create(CultureInfo.InvariantCulture, $"{setting.File}, line {setting.Line}: the value of {setting.Key} cannot be read.");

        return new AnalysisNotReadyException(message);
    }
}