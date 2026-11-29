using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CF.Core.Collections;

namespace CF.Core.Services;

/// <summary>Reads the files in parallel and merges their exemptions in file and line order.</summary>
internal sealed class ExemptionScanWork
{
    private readonly ExemptionFileReader _reader;
    private readonly List<OwnedExemptionFile> _files;
    private readonly List<ExemptionEntry>[] _found;
    private readonly CancellationToken _cancellationToken;

    public ExemptionScanWork(ExemptionFileReader reader, List<OwnedExemptionFile> files, CancellationToken cancellationToken)
    {
        _reader = reader;
        _files = files;
        _found = new List<ExemptionEntry>[files.Count];
        _cancellationToken = cancellationToken;
    }

    public List<ExemptionEntry> Run()
    {
        var options = new ParallelOptions { CancellationToken = _cancellationToken, TaskScheduler = TaskScheduler.Default };

        Parallel.For(0, _files.Count, options, ReadAt);

        var entries = new List<ExemptionEntry>();

        foreach(var found in _found)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            entries.AddRange(found);
        }

        StableSort.Sort(entries, CompareEntries);

        _cancellationToken.ThrowIfCancellationRequested();

        return entries;
    }

    private void ReadAt(int index)
    {
        _found[index] = _reader.Read(_files[index]);
    }

    private static int CompareEntries(ExemptionEntry left, ExemptionEntry right)
    {
        var byFile = string.CompareOrdinal(left.File, right.File);

        if(byFile != 0)
            return byFile;

        return left.Line.CompareTo(right.Line);
    }
}