using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// Rolls the kept answers: what a private copy keeps is cut down to a budget, the oldest files first, and the files of the
/// layout that was one file for each key in one folder are removed.
/// </summary>
/// <remarks>
/// Trimming is only housekeeping: a file that cannot be deleted now is left for the next save, and nothing here fails a
/// review.
/// </remarks>
internal sealed class KeptAnswersTrim
{
    /// <summary>
    /// The number of newest files that are kept whatever their size: the tree before the next push is the one just
    /// built, and the one built before it is the tree before that.
    /// </summary>
    private static int AlwaysKept { get; } = 2;

    private readonly IFileSystem _fileSystem;
    private readonly string _answersFolder;
    private readonly long _budget;

    public KeptAnswersTrim(IFileSystem fileSystem, string answersFolder, long budget)
    {
        _fileSystem = fileSystem;
        _answersFolder = answersFolder;
        _budget = budget;
    }

    /// <summary>
    /// Cuts the folder of one private copy down to the budget, and removes the old layout's files.
    /// </summary>
    public void Trim(string copyFolder)
    {
        TryRemoveOldLayout();
        TryRemoveBeyondBudget(copyFolder);
    }

    private void TryRemoveOldLayout()
    {
        try
        {
            foreach(var path in _fileSystem.FindFiles(_answersFolder, ".json", new List<string>()))
            {
                var isDirectlyInAnswers = string.Equals(ToolchainPaths.FolderOf(path), _answersFolder, ToolchainPaths.Comparison);

                if(isDirectlyInAnswers)
                    TryDelete(path);
            }
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // what could not be listed now is tried again at the next save
        }
    }

    private void TryRemoveBeyondBudget(string copyFolder)
    {
        try
        {
            RemoveBeyondBudget(copyFolder);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // what could not be listed now is tried again at the next save
        }
    }

    private void RemoveBeyondBudget(string copyFolder)
    {
        var entries = ReadEntries(copyFolder);
        var total = 0L;
        var isFull = false;

        entries.Sort(KeptFileEntry.NewestFirst);

        for(var i = 0; i < entries.Count; i++)
        {
            isFull = isFull || (i >= AlwaysKept && total + entries[i].Size > _budget);

            if(isFull)
            {
                TryDelete(entries[i].Path);
            }
            else
            {
                total += entries[i].Size;
            }
        }
    }

    private List<KeptFileEntry> ReadEntries(string copyFolder)
    {
        var entries = new List<KeptFileEntry>();

        foreach(var path in _fileSystem.FindFiles(copyFolder, KeptAnswers.FileExtension, new List<string>()))
        {
            try
            {
                entries.Add(new KeptFileEntry { Path = path, Size = _fileSystem.FileSize(path), LastWriteUtc = _fileSystem.LastWriteTimeUtc(path) });
            }
            catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
            {
                // another review removed it at this moment
            }
        }

        return entries;
    }

    private void TryDelete(string path)
    {
        try
        {
            _fileSystem.DeleteFile(path);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            // held open by a review that is reading it: left for the next save
        }
    }
}