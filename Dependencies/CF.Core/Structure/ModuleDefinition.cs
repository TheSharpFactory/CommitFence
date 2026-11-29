using System.Collections.Generic;

namespace CF.Core.Structure;

/// <summary>
/// A module: a name and the selectors that say which code belongs to it.
/// </summary>
public sealed class ModuleDefinition
{
    /// <summary>
    /// Creates a module.
    /// </summary>
    /// <param name="name">The name layer directions use.</param>
    /// <param name="selectors">What belongs to the module: code that any selector matches.</param>
    public ModuleDefinition(string name, IReadOnlyList<ModuleSelector> selectors)
    {
        Name = name;
        Selectors = selectors;
    }

    /// <summary>
    /// The name layer directions use.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// What belongs to the module: code that any selector matches.
    /// </summary>
    public IReadOnlyList<ModuleSelector> Selectors { get; }

    /// <summary>
    /// Whether any selector names code by folder, which only code whose file is known can match.
    /// </summary>
    public bool IsNamedByFolder
    {
        get { return HasSelectorOfKind(ModuleSelectorKind.Folder); }
    }

    /// <summary>
    /// Whether code in this namespace, assembly and file belongs to the module.
    /// </summary>
    /// <param name="namespaceName">The namespace of the code.</param>
    /// <param name="assembly">The assembly of the code.</param>
    /// <param name="file">The file of the code, empty when it is not known.</param>
    /// <returns>True when any selector matches the code.</returns>
    public bool Contains(string namespaceName, string assembly, string file)
    {
        foreach(var selector in Selectors)
        {
            if(selector.Matches(namespaceName, assembly, file))
                return true;
        }

        return false;
    }

    private bool HasSelectorOfKind(ModuleSelectorKind kind)
    {
        foreach(var selector in Selectors)
        {
            if(selector.Kind == kind)
                return true;
        }

        return false;
    }
}