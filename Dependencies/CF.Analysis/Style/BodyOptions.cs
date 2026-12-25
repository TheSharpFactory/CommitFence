namespace CF.Analysis.Style;

/// <summary>
/// What the checks of bodies, in braces or behind an arrow, ask of one source file. A check that is off is null.
/// </summary>
internal sealed class BodyOptions
{
    public static BodyOptions AllOff { get; } = new BodyOptions();

    /// <summary>IDE0022.</summary>
    public StyleOption Methods { get; init; }

    /// <summary>IDE0021.</summary>
    public StyleOption Constructors { get; init; }

    /// <summary>IDE0023, from the preference it shares with <see cref="Operators" />.</summary>
    public StyleOption Conversions { get; init; }

    /// <summary>IDE0024, the operators that are no conversions.</summary>
    public StyleOption Operators { get; init; }

    /// <summary>IDE0061.</summary>
    public StyleOption LocalFunctions { get; init; }

    /// <summary>IDE0025.</summary>
    public StyleOption Properties { get; init; }

    /// <summary>IDE0026.</summary>
    public StyleOption Indexers { get; init; }

    /// <summary>IDE0027.</summary>
    public StyleOption Accessors { get; init; }

    /// <summary>IDE0053.</summary>
    public StyleOption Lambdas { get; init; }

    /// <summary>
    /// The form asked of a property while <see cref="Properties" /> is turned off and <see cref="Accessors" /> is on: a
    /// getter whose property this form would convert is left alone. Null when there is no such form.
    /// </summary>
    public StylePreference? PropertyPriority { get; init; }

    /// <summary>As <see cref="PropertyPriority" />, for an indexer and <see cref="Indexers" />.</summary>
    public StylePreference? IndexerPriority { get; init; }

    /// <summary>Whether no check reports. A priority alone reports nothing.</summary>
    public bool AreAllOff
    {
        get
        {
            return Methods == null && Constructors == null && Conversions == null && Operators == null && LocalFunctions == null
                && Properties == null && Indexers == null && Accessors == null && Lambdas == null;
        }
    }

    /// <summary>
    /// Whether an answer can depend on the project's C# version: an arrow is only asked for where that version has it,
    /// while braces are always allowed.
    /// </summary>
    public bool NeedsLanguageVersion
    {
        get
        {
            foreach(var option in new StyleOption[] { Methods, Constructors, Conversions, Operators, LocalFunctions, Properties, Indexers, Accessors, Lambdas })
            {
                if(option != null && IsArrow(option.Choice))
                    return true;
            }

            return IsArrow(PropertyPriority) || IsArrow(IndexerPriority);
        }
    }

    private static bool IsArrow(StylePreference? choice)
    {
        return choice == StylePreference.ExpressionBody || choice == StylePreference.SingleLineExpressionBody;
    }
}