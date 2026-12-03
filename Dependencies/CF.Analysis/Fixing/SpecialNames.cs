using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis.Fixing;

/// <summary>
/// The types C# writes with a keyword, taken from the special types of the compiler: asked of a compilation of the .NET that
/// is installed, once.
/// </summary>
internal static class SpecialNames
{
    private static readonly Lazy<IReadOnlyList<SpecialName>> _all = new Lazy<IReadOnlyList<SpecialName>>(Build, LazyThreadSafetyMode.PublicationOnly);

    private static string RuntimeAssembly { get; } = "System.Runtime.dll";

    private static string CompilationName { get; } = "SpecialTypes";

    /// <summary>Every type that has a keyword, in the order of the compiler; empty when no .NET is installed.</summary>
    public static IReadOnlyList<SpecialName> All
    {
        get
        {
            return _all.Value;
        }
    }

    /// <summary>The type whose keyword is the text, or nothing when no type has it.</summary>
    /// <param name="keyword">The text.</param>
    public static SpecialName FindByKeyword(string keyword)
    {
        foreach(var special in _all.Value)
        {
            if(string.CompareOrdinal(special.Keyword, keyword) == 0)
                return special;
        }

        return null;
    }

    /// <summary>The type whose simple .NET name is the text, or nothing when no type that has a keyword has it.</summary>
    /// <param name="netName">The text.</param>
    public static SpecialName FindByNetName(string netName)
    {
        foreach(var special in _all.Value)
        {
            if(string.CompareOrdinal(special.NetName, netName) == 0)
                return special;
        }

        return null;
    }

    private static IReadOnlyList<SpecialName> Build()
    {
        var names = new List<SpecialName>();
        var compilation = CompilationOfTheRuntime();

        if(compilation == null)
            return names;

        var format = new SymbolDisplayFormat(
            typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
            miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

        foreach(var kind in Enum.GetValues<SpecialType>())
        {
            if(kind == SpecialType.None || kind == SpecialType.System_Void)
                continue;

            var type = compilation.GetSpecialType(kind);
            var written = type.ToDisplayString(format);

            if(type.TypeKind != TypeKind.Error && !written.AsSpan().Contains('.'))
                names.Add(new SpecialName(written, type.Name, type.GetDocumentationCommentId()));
        }

        return names;
    }

    // A compilation that holds only the assembly that defines the special types.
    private static CSharpCompilation CompilationOfTheRuntime()
    {
        var references = new List<MetadataReference>();

        try
        {
            foreach(var path in ReferenceAssemblies.Installed())
            {
                if(string.CompareOrdinal(Path.GetFileName(path), RuntimeAssembly) == 0)
                    references.Add(LoadedReferences.Of(path));
            }
        }
        catch(SdkNotFoundException)
        {
            return null;
        }

        return CSharpCompilation.Create(CompilationName, null, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }
}