namespace CF.Analysis.Style;

/// <summary>
/// A line of one key that applies to a source file, by where it stands in the chain of .editorconfig files.
/// </summary>
internal sealed class MarkedSetting
{
    public MarkedSetting(int config, int headerLine, int line, string value)
    {
        Config = config;
        HeaderLine = headerLine;
        Line = line;
        Value = value;
    }

    /// <summary>The place of the file in the chain, from 0 for the outermost.</summary>
    public int Config { get; }

    /// <summary>The line of the section's header, from 0.</summary>
    public int HeaderLine { get; }

    /// <summary>The line of the setting, from 0.</summary>
    public int Line { get; }

    public string Value { get; }

    /// <summary>The order in which the lines apply: a later one overrides an earlier one.</summary>
    public static int Order(MarkedSetting first, MarkedSetting second)
    {
        if(first.Config != second.Config)
            return first.Config.CompareTo(second.Config);

        return first.Line.CompareTo(second.Line);
    }
}