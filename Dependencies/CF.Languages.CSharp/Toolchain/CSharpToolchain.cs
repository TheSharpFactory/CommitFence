using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Languages.CSharp.Meaning;
using CF.Languages.CSharp.Reader;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// What a review still asks of C#'s own tools: which files are project files, and to drop what older versions kept on
/// disk.
/// </summary>
/// <remarks>
/// It builds nothing and never changes the reviewed tree.
/// </remarks>
internal sealed class CSharpToolchain : IToolchain
{
    private readonly IFileSystem _fileSystem;
    private readonly KeptAnswers _kept;
    private readonly IDataFolder _dataFolder;

    public CSharpToolchain(IFileSystem fileSystem, IDataFolder dataFolder)
    {
        _fileSystem = fileSystem;
        _dataFolder = dataFolder;
        _kept = new KeptAnswers(fileSystem, dataFolder);
    }

    public bool IsProjectFile(string path)
    {
        return ProjectFileReader.IsProjectFile(path);
    }

    public void Forget(string treeFolder)
    {
        try
        {
            new KeptEvidence(_fileSystem, _dataFolder, treeFolder).RemoveExcept(new List<string>());
            _kept.RemoveOf(treeFolder);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // what could not be dropped now is small, and nothing reads it again
        }
    }
}