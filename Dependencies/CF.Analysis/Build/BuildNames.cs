namespace CF.Analysis.Build;

/// <summary>
/// The names of the elements, attributes and metadata of a build file that the reading of a project's usings looks at, each
/// written once.
/// </summary>
internal static class BuildNames
{
    /// <summary>The group of properties.</summary>
    public static string PropertyGroup { get; } = "PropertyGroup";

    /// <summary>The group of items.</summary>
    public static string ItemGroup { get; } = "ItemGroup";

    /// <summary>The choice between groups.</summary>
    public static string Choose { get; } = "Choose";

    /// <summary>A branch of a choice that applies when its condition holds.</summary>
    public static string When { get; } = "When";

    /// <summary>The branch of a choice that applies when no other did.</summary>
    public static string Otherwise { get; } = "Otherwise";

    /// <summary>The import of another file.</summary>
    public static string Import { get; } = "Import";

    /// <summary>The group of imports.</summary>
    public static string ImportGroup { get; } = "ImportGroup";

    /// <summary>The SDK, as an attribute of the project or of an import, or as an element of its own.</summary>
    public static string Sdk { get; } = "Sdk";

    /// <summary>The name of an SDK element.</summary>
    public static string Name { get; } = "Name";

    /// <summary>The item type the SDK turns into global usings.</summary>
    public static string Using { get; } = "Using";

    /// <summary>The condition of an element.</summary>
    public static string Condition { get; } = "Condition";

    /// <summary>The items an item element adds.</summary>
    public static string Include { get; } = "Include";

    /// <summary>The items left out of what an item element adds.</summary>
    public static string Exclude { get; } = "Exclude";

    /// <summary>The items an item element removes.</summary>
    public static string Remove { get; } = "Remove";

    /// <summary>The items whose metadata an item element changes.</summary>
    public static string Update { get; } = "Update";

    /// <summary>The file an import reads.</summary>
    public static string Project { get; } = "Project";

    /// <summary>The alias a using is given.</summary>
    public static string Alias { get; } = "Alias";

    /// <summary>Whether a using brings in the members of a type.</summary>
    public static string Static { get; } = "Static";
}