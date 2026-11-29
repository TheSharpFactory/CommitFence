using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CF.Core.Structure;

/// <summary>
/// The structure rules of the settings file, including the declarations this version does not judge.
/// </summary>
public sealed class StructureRules
{
    /// <summary>
    /// Creates the rules.
    /// </summary>
    /// <param name="modules">The modules, in the order of the file.</param>
    /// <param name="directions">Which module may use which.</param>
    /// <param name="references">The reference rules as written, or nothing when the file has none.</param>
    /// <param name="layout">The layout rules as written, or nothing when the file has none.</param>
    public StructureRules(IReadOnlyList<ModuleDefinition> modules, LayerDirections directions, IReadOnlyList<JsonElement> references = null, IReadOnlyList<JsonElement> layout = null)
    {
        Modules = modules;
        Directions = directions;
        References = references;
        Layout = layout;
    }

    /// <summary>
    /// The modules, in the order of the file.
    /// </summary>
    public IReadOnlyList<ModuleDefinition> Modules { get; }

    /// <summary>
    /// Which module may use which.
    /// </summary>
    public LayerDirections Directions { get; }

    /// <summary>The reference rules as written, if present.</summary>
    public IReadOnlyList<JsonElement> References { get; }

    /// <summary>The layout rules as written, if present.</summary>
    public IReadOnlyList<JsonElement> Layout { get; }

    /// <summary>
    /// Rules that say nothing: a settings file without a structure part.
    /// </summary>
    public static StructureRules None { get; } = new StructureRules(new List<ModuleDefinition>(), new LayerDirections(new List<ModulePair>(), new List<ModulePair>()));

    /// <summary>
    /// Whether there is nothing to judge.
    /// </summary>
    public bool IsEmpty
    {
        get { return Modules.Count == 0 || Directions.IsEmpty; }
    }

    /// <summary>
    /// The name of the first module that holds code in this namespace, assembly and file, or nothing when no module
    /// does.
    /// </summary>
    /// <param name="namespaceName">The namespace of the code.</param>
    /// <param name="assembly">The name of the assembly the code is in.</param>
    /// <param name="file">The path of the file that holds the code.</param>
    /// <returns>The name of the first module that holds the code, or nothing when no module does.</returns>
    public string FindModule(string namespaceName, string assembly, string file)
    {
        foreach(var module in Modules)
        {
            if(module.Contains(namespaceName, assembly, file))
                return module.Name;
        }

        return null;
    }

    /// <summary>
    /// Whether the module of a used type whose file is not known cannot be told and could matter: a module named by
    /// folder, listed before the module the namespace and assembly alone give (or before all of them, when they give
    /// none), could hold the type, and code of the using module may not use that module.
    /// </summary>
    /// <param name="fromModule">The name of the module whose code uses the type.</param>
    /// <param name="usedNamespace">The namespace of the used type.</param>
    /// <param name="usedAssembly">The name of the assembly of the used type.</param>
    /// <returns>True when a module named by folder could hold the type and the using module may not use it.</returns>
    public bool IsPlacementOpen(string fromModule, string usedNamespace, string usedAssembly)
    {
        var decided = IndexOfModuleHolding(usedNamespace, usedAssembly);
        var candidates = decided < 0 ? Modules.Count : decided;

        for(var i = 0; i < candidates; i++)
        {
            var module = Modules[i];

            if(module.IsNamedByFolder && !Directions.Permits(fromModule, module.Name))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The rules written out in one text, the same for the same rules: two settings files with the same structure rules
    /// have the same text.
    /// </summary>
    /// <returns>The text of the rules; empty for rules that say nothing.</returns>
    public string Describe()
    {
        if(this == None)
            return string.Empty;

        var description = new StringBuilder();

        foreach(var module in Modules)
        {
            AddField(description, "module");
            AddField(description, module.Name);
            AddList(description, "parts", TextsOf(module.Selectors));
        }

        AddList(description, "allow", Directions.HasAllowList ? TextsOf(Directions.Allow) : null);
        AddList(description, "forbid", Directions.HasForbidList ? TextsOf(Directions.Forbid) : null);
        AddField(description, NoCyclesText());
        AddList(description, "references", RawTextsOf(References));
        AddList(description, "layout", RawTextsOf(Layout));

        return description.ToString();
    }

    private int IndexOfModuleHolding(string usedNamespace, string usedAssembly)
    {
        for(var i = 0; i < Modules.Count; i++)
        {
            if(Modules[i].Contains(usedNamespace, usedAssembly, string.Empty))
                return i;
        }

        return -1;
    }

    private string NoCyclesText()
    {
        if(!Directions.NoCycles.HasValue)
            return string.Empty;

        return Directions.NoCycles.Value.ToString();
    }

    private static List<string> TextsOf(IReadOnlyList<ModuleSelector> selectors)
    {
        var texts = new List<string>();

        foreach(var selector in selectors)
        {
            texts.Add(selector.ToString());
        }

        return texts;
    }

    private static List<string> TextsOf(IReadOnlyList<ModulePair> pairs)
    {
        var texts = new List<string>();

        foreach(var pair in pairs)
        {
            texts.Add(pair.ToString());
        }

        return texts;
    }

    private static List<string> RawTextsOf(IReadOnlyList<JsonElement> rules)
    {
        if(rules == null)
            return null;

        var texts = new List<string>();

        foreach(var rule in rules)
        {
            texts.Add(rule.GetRawText());
        }

        return texts;
    }

    private static void AddList(StringBuilder description, string name, List<string> entries)
    {
        if(entries == null)
            return;

        AddField(description, name);
        AddField(description, entries.Count.ToString(CultureInfo.InvariantCulture));

        foreach(var entry in entries)
        {
            AddField(description, entry);
        }
    }

    private static void AddField(StringBuilder description, string value)
    {
        description.Append(value.Length.ToString(CultureInfo.InvariantCulture));
        description.Append(':');
        description.Append(value);
    }
}