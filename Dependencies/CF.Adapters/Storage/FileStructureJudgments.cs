using System;
using System.IO;
using System.Text.Json;
using CF.Core.Ports;

namespace CF.Adapters.Storage;

/// <summary>Keeps the last judgment of layer directions in a repository's data folder.</summary>
public sealed class FileStructureJudgments : IStructureJudgments
{
    private readonly IDataFolder _dataFolder;
    private readonly IFileSystem _files;

    /// <summary>
    /// Creates the store.
    /// </summary>
    /// <param name="dataFolder">Names the folder of the product's own data, where the judgments live.</param>
    /// <param name="files">The files of the machine.</param>
    public FileStructureJudgments(IDataFolder dataFolder, IFileSystem files)
    {
        _dataFolder = dataFolder;
        _files = files;
    }

    private static string FileName { get; } = "structure-judgment.json";

    /// <inheritdoc />
    public StructureJudgment Read(RepositoryLocation repository)
    {
        try
        {
            var path = Path.Combine(FolderOf(repository), FileName);

            if(!_files.FileExists(path))
                return null;

            var judgment = JsonSerializer.Deserialize(_files.ReadAllText(path), StructureJudgmentJsonContext.Default.StructureJudgment);

            return IsValid(judgment) ? judgment : null;
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException || exception is JsonException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public void Save(RepositoryLocation repository, StructureJudgment judgment)
    {
        var temporary = (string)null;

        try
        {
            var folder = FolderOf(repository);

            _files.CreateFolder(folder);
            var path = Path.Combine(folder, FileName + "." + Guid.NewGuid().ToString("N") + ".new");

            _files.WriteNewFile(path, JsonSerializer.Serialize(judgment, StructureJudgmentJsonContext.Default.StructureJudgment));
            temporary = path;
            _files.ReplaceFile(temporary, Path.Combine(folder, FileName));
            temporary = null;
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            if(temporary != null)
                RemoveTemporary(temporary);
        }
    }

    private static bool IsValid(StructureJudgment judgment)
    {
        if(judgment == null || judgment.EndedAt == default || judgment.Breaches == null)
            return false;

        foreach(var breach in judgment.Breaches)
        {
            if(!IsComplete(breach))
                return false;
        }

        return true;
    }

    private static bool IsComplete(StructureBreach breach)
    {
        return breach != null && breach.FromModule != null && breach.ToModule != null
            && breach.Member != null && breach.UsedType != null && breach.File != null && breach.Line > 0;
    }

    private void RemoveTemporary(string path)
    {
        try
        {
            _files.DeleteFile(path);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // A temporary record that cannot be removed does not affect the review.
        }
    }

    private string FolderOf(RepositoryLocation repository)
    {
        return RepositoryDataFolder.For(_dataFolder.RootFolder, repository);
    }
}