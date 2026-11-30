using System;
using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Facts;
using CF.Analysis.Reader;
using CF.Core.Code;

namespace CF.Analysis;

/// <summary>
/// Tells, over the files of one folder, which const fields are needed as constants, and adds the answer to each of them.
/// </summary>
/// <remarks>
/// A const field is needed when some file names it where the language needs a constant, or when the initializer of a
/// const field that is needed itself names it. One file cannot tell: the name may be in another file, and the chain may
/// run through several.
/// </remarks>
internal static class ConstNeeds
{
    /// <summary>
    /// Adds the property neededAsConstant to every const field of the files.
    /// </summary>
    /// <param name="files">Every file of the folder, read.</param>
    public static void Answer(IReadOnlyList<WalkedFile> files)
    {
        var needed = FindNeeded(files);

        foreach(var file in files)
        {
            foreach(var field in file.ConstFields)
            {
                field.Properties.Add(new Property(FieldType.NeededAsConstant, PropertyKind.Meaning, PropertyValue.FromBoolean(IsAnyNeeded(field, needed))));
            }
        }
    }

    // A search that starts from the fields named where a constant is needed and follows the chains.
    private static HashSet<string> FindNeeded(IReadOnlyList<WalkedFile> files)
    {
        var needed = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Queue<string>();
        var chains = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach(var file in files)
        {
            foreach(var key in file.NeededConstKeys)
            {
                if(needed.Add(key))
                    pending.Enqueue(key);
            }

            foreach(var chain in file.ConstChains)
            {
                AddChain(chains, chain);
            }
        }

        while(pending.Count > 0)
        {
            if(!chains.TryGetValue(pending.Dequeue(), out var named))
                continue;

            foreach(var key in named)
            {
                if(needed.Add(key))
                    pending.Enqueue(key);
            }
        }

        return needed;
    }

    private static void AddChain(Dictionary<string, List<string>> chains, ConstChain chain)
    {
        if(!chains.TryGetValue(chain.Holder, out var names))
        {
            names = new List<string>();
            chains[chain.Holder] = names;
        }

        names.Add(chain.Named);
    }

    private static bool IsAnyNeeded(PendingConstField field, HashSet<string> needed)
    {
        foreach(var key in field.Keys)
        {
            if(needed.Contains(key))
                return true;
        }

        return false;
    }
}