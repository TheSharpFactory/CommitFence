namespace CF.Analysis.Build;

/// <summary>
/// One Using item of a build, and the line of code the SDK writes for it into the global usings of the project.
/// </summary>
internal sealed class UsingItem
{
    public UsingItem(string include, string alias, bool isStatic)
    {
        Include = include;
        Alias = alias;
        IsStatic = isStatic;
    }

    /// <summary>What the SDK writes before the name in every line, so that the name is read from the global namespace.</summary>
    public static string GlobalPrefix { get; } = "global::";

    /// <summary>The namespace or type the item names.</summary>
    public string Include { get; }

    /// <summary>The alias it is given; empty for none.</summary>
    public string Alias { get; set; }

    /// <summary>Whether the members of the type are brought in, as using static does.</summary>
    public bool IsStatic { get; set; }

    /// <summary>
    /// The line the SDK writes: global using global::X;, global using A = global::X; or global using static global::X;.
    /// </summary>
    /// <returns>The line of C#.</returns>
    public string Line()
    {
        var staticWord = IsStatic ? "static " : string.Empty;
        var alias = string.IsNullOrEmpty(Alias) ? string.Empty : Alias + " = ";

        return "global using " + staticWord + alias + GlobalPrefix + Include + ";";
    }
}