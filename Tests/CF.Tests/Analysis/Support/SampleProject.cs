using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using CF.Core.Texts;

namespace CF.Tests.Analysis.Support;

/// <summary>
/// One source file written to a folder of its own, as a project of the test, and removed with it.
/// </summary>
internal sealed class SampleProject : IDisposable
{
    private static readonly IReadOnlyList<string> _runtimeReferences = FindRuntimeReferences();

    public SampleProject(string text)
    {
        Folder = Path.Combine(TestPaths.Temp, "cf-analysis-" + Guid.NewGuid().ToString("N"));
        SourceFile = Path.Combine(Folder, "Sample.cs");
        Directory.CreateDirectory(Folder);
        File.WriteAllText(SourceFile, text);
    }

    /// <summary>The folder of the project.</summary>
    public string Folder { get; }

    /// <summary>The full path of its one source file.</summary>
    public string SourceFile { get; }

    /// <summary>The project with the references of the test's own runtime.</summary>
    public ProjectSource WithRuntime()
    {
        return new ProjectSource { Name = "Sample", Files = new string[] { SourceFile }, References = _runtimeReferences };
    }

    /// <summary>The same project with no reference at all.</summary>
    public ProjectSource WithoutReferences()
    {
        return new ProjectSource { Name = "Sample", Files = new string[] { SourceFile } };
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Directory.Delete(Folder, true);
    }

    // The managed assemblies of the runtime that runs the tests: the framework's own, with no native library among them.
    private static List<string> FindRuntimeReferences()
    {
        var platform = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES");
        var references = new List<string>();

        foreach(var path in TextPieces.PiecesOf(platform.AsSpan(), Path.PathSeparator))
        {
            var name = Path.GetFileName(path.AsSpan());

            if(name.StartsWith("System.", StringComparison.Ordinal) || name.SequenceEqual("mscorlib.dll") || name.SequenceEqual("netstandard.dll"))
                references.Add(path);
        }

        return references;
    }
}