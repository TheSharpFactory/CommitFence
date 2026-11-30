using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;

namespace CF.Analysis;

/// <summary>
/// The reference assemblies the process has loaded, kept in memory for its life so that the second and later analyses of
/// one run do not load them again. Nothing is written to disk.
/// </summary>
internal static class LoadedReferences
{
    private static readonly ConcurrentDictionary<string, MetadataReference> _loaded = new ConcurrentDictionary<string, MetadataReference>(FilePaths.Comparer());

    /// <summary>
    /// The reference to the assembly at the path: made on the first ask, the same one on every later ask.
    /// </summary>
    /// <param name="path">The full path of the assembly.</param>
    /// <returns>The reference, which the compiler reads the assembly through.</returns>
    public static MetadataReference Of(string path)
    {
        return _loaded.GetOrAdd(path, Create);
    }

    private static MetadataReference Create(string path)
    {
        return MetadataReference.CreateFromFile(path);
    }
}