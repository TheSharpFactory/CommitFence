using System;
using System.IO;
using CF.Core.Ports;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Puts a text or some bytes in a file in one step: they are written beside the file under a name of its own and moved
/// over it, so a review that reads the file at the same moment sees a whole file, the one before or the new one, never
/// half of one.
/// </summary>
internal sealed class OneStepFile
{
    private readonly IFileSystem _fileSystem;

    public OneStepFile(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
    }

    public void Put(string path, string text)
    {
        var beside = path + "." + Guid.NewGuid().ToString("N");

        _fileSystem.WriteNewFile(beside, text);

        try
        {
            _fileSystem.ReplaceFile(beside, path);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // the file is held open by another review that put it there at this moment: nothing is lost when what it wrote is this text
            _fileSystem.DeleteFile(beside);

            if(!_fileSystem.FileExists(path) || string.CompareOrdinal(_fileSystem.ReadAllText(path), text) != 0)
                throw;
        }
    }

    public void Put(string path, byte[] bytes)
    {
        var beside = path + "." + Guid.NewGuid().ToString("N");

        _fileSystem.WriteNewFile(beside, bytes.AsSpan());

        try
        {
            _fileSystem.ReplaceFile(beside, path);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // the file is held open by another review that put it there at this moment: nothing is lost when what it wrote is these bytes
            _fileSystem.DeleteFile(beside);

            if(!_fileSystem.FileExists(path) || !HoldsBytes(path, bytes))
                throw;
        }
    }

    private bool HoldsBytes(string path, byte[] bytes)
    {
        using(var stream = _fileSystem.OpenRead(path))
        {
            var held = new MemoryStream();

            stream.CopyTo(held);

            return held.GetBuffer().AsSpan(0, (int)held.Length).SequenceEqual(bytes);
        }
    }
}