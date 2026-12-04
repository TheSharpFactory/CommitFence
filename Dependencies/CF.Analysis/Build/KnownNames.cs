using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Build;

/// <summary>
/// Tells whether the namespace or type a global using names exists in what the analysis reads, the reference assemblies and
/// the declarations of the code, and which files of the code declare a name. Only declarations are read: no method body is
/// bound.
/// </summary>
internal sealed class KnownNames
{
    private readonly INamespaceSymbol _global;

    /// <summary>
    /// Reads the names from the global namespace of a compilation of the code and the reference assemblies.
    /// </summary>
    /// <param name="global">The global namespace of the compilation.</param>
    public KnownNames(INamespaceSymbol global)
    {
        _global = global;
    }

    /// <summary>
    /// Whether the namespace or type a global using names exists.
    /// </summary>
    /// <param name="directive">The line, such as global using global::System;.</param>
    /// <returns>True when every part of the name is a namespace or a type that exists.</returns>
    public bool Has(string directive)
    {
        var line = directive.AsSpan();
        var start = line.IndexOf(UsingItem.GlobalPrefix.AsSpan(), StringComparison.Ordinal);

        if(start < 0)
            return false;

        var name = line.Slice(start + UsingItem.GlobalPrefix.Length);
        var end = name.IndexOfAny(';', '<');

        if(end >= 0)
            name = name.Slice(0, end);

        return Exists(name.Trim());
    }

    /// <summary>
    /// The files of code that declare a namespace or a type of a name directly in the global namespace.
    /// </summary>
    /// <param name="name">The name, as an alias of a global using gives it.</param>
    /// <returns>The full path of each file that declares one, once for each declaration; empty for none.</returns>
    public IReadOnlyList<string> FilesDeclaring(string name)
    {
        var files = new List<string>();

        foreach(var member in _global.GetMembers(name))
        {
            foreach(var location in member.Locations)
            {
                if(location.IsInSource)
                    files.Add(location.SourceTree.FilePath);
            }
        }

        return files;
    }

    private bool Exists(ReadOnlySpan<char> name)
    {
        var current = (INamespaceOrTypeSymbol)_global;
        var rest = name;

        while(rest.Length > 0)
        {
            var dot = rest.IndexOf('.');
            var part = (dot >= 0 ? rest.Slice(0, dot) : rest).Trim().ToString();

            rest = dot >= 0 ? rest.Slice(dot + 1) : ReadOnlySpan<char>.Empty;
            current = MemberNamed(current, part);

            if(current == null)
                return false;
        }

        return true;
    }

    private static INamespaceOrTypeSymbol MemberNamed(INamespaceOrTypeSymbol container, string name)
    {
        foreach(var member in container.GetMembers(name))
        {
            if(member is INamespaceOrTypeSymbol found)
                return found;
        }

        return null;
    }
}