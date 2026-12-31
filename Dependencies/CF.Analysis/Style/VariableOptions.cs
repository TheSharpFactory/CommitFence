namespace CF.Analysis.Style;

/// <summary>
/// What the checks of "var" and of written types, IDE0007 and IDE0008, ask of one source file. Each kind of variable has
/// a preference of its own, so one file can ask for both. A kind whose check is off is null.
/// </summary>
internal sealed class VariableOptions
{
    public static VariableOptions AllOff { get; } = new VariableOptions();

    /// <summary>For a variable of a type that C# has a keyword for.</summary>
    public StyleOption BuiltIn { get; init; }

    /// <summary>For a variable whose value names its type.</summary>
    public StyleOption Apparent { get; init; }

    /// <summary>For every other variable.</summary>
    public StyleOption Elsewhere { get; init; }

    /// <summary>
    /// Whether the preference for built-in types asks for "var", even if <see cref="BuiltIn" /> is turned off: the SDK
    /// also goes by it to tell what kind a literal is. False without that preference.
    /// </summary>
    public bool PreferBuiltInVar { get; init; }

    /// <summary>Whether no check reports. <see cref="PreferBuiltInVar" /> alone reports nothing.</summary>
    public bool AreAllOff
    {
        get
        {
            return BuiltIn == null && Apparent == null && Elsewhere == null;
        }
    }

    /// <summary>Whether a check that reports asks for "var", IDE0007.</summary>
    public bool WantsVar
    {
        get
        {
            return Asks(StylePreference.ImplicitType);
        }
    }

    /// <summary>Whether a check that reports asks for a written type, IDE0008.</summary>
    public bool WantsExplicit
    {
        get
        {
            return Asks(StylePreference.ExplicitType);
        }
    }

    private bool Asks(StylePreference choice)
    {
        return Asks(BuiltIn, choice) || Asks(Apparent, choice) || Asks(Elsewhere, choice);
    }

    private static bool Asks(StyleOption option, StylePreference choice)
    {
        return option != null && option.Choice == choice;
    }
}