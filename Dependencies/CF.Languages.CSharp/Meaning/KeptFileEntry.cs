using System;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// One kept file as the rolling of a private copy's folder sees it: where it is, how large, and when it was written.
/// </summary>
internal sealed class KeptFileEntry
{
    public string Path { get; set; }

    public long Size { get; set; }

    public DateTime LastWriteUtc { get; set; }

    /// <summary>
    /// Orders entries with the newest first; entries written at the same moment are ordered by path, so that the order
    /// never depends on how the folder was listed.
    /// </summary>
    public static int NewestFirst(KeptFileEntry left, KeptFileEntry right)
    {
        var byTime = right.LastWriteUtc.CompareTo(left.LastWriteUtc);

        return byTime != 0 ? byTime : string.CompareOrdinal(left.Path, right.Path);
    }
}