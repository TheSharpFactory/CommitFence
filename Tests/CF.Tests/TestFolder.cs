using System;
using System.IO;

namespace CF.Tests;

/// <summary>
/// A temporary folder that is deleted, with everything in it, when the test is done.
/// </summary>
internal sealed class TestFolder : IDisposable
{
    public TestFolder()
    {
        Path = System.IO.Path.Combine(TestPaths.Temp, "cf-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        if(Directory.Exists(Path))
            Directory.Delete(Path, true);
    }
}