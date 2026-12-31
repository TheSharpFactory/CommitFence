using System;
using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Facts;
using CF.Analysis.Reader;
using CF.Core.Code;

namespace CF.Analysis;

/// <summary>
/// Tells which const fields are needed as constants, over the files of one folder or from one file alone, and adds the
/// answer to each of them.
/// </summary>
/// <remarks>
/// A const field is needed when some file names it where the language needs a constant, or when the initializer of a
/// const field that is needed itself names it. The name may be in another file, and the chain may run through several, so
/// one file alone answers only what it proves. A field whose value goes to something no file that is read declares, such as
/// the parameter of a method of another file, has no answer either, unless it is needed elsewhere.
/// </remarks>
internal static class ConstNeeds
{
    /// <summary>
    /// Adds the property neededAsConstant to the const fields of the files, except where a need is not known.
    /// </summary>
    /// <param name="files">Every file of the folder, read.</param>
    public static void Answer(IReadOnlyList<WalkedFile> files)
    {
        var needed = new HashSet<string>(StringComparer.Ordinal);
        var unknown = new HashSet<string>(StringComparer.Ordinal) { ConstFactWriter.UnseenTarget };
        var chains = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach(var file in files)
        {
            needed.UnionWith(file.NeededConstKeys);
            AddChains(chains, file);
        }

        FollowChains(needed, chains);
        FollowChains(unknown, chains);

        foreach(var file in files)
        {
            AddAnswers(file, needed, unknown);
        }
    }

    /// <summary>
    /// Adds the property neededAsConstant to the const fields that one file alone answers for: true where the file shows the
    /// need, false where nothing outside it can need the field. Any other const field is left without the property.
    /// </summary>
    /// <param name="file">The file, read without the others.</param>
    public static void AnswerAlone(WalkedFile file)
    {
        if(file.ConstFields.Count == 0)
            return;

        var needed = new HashSet<string>(file.NeededConstKeys, StringComparer.Ordinal);
        var unknown = new HashSet<string>(StringComparer.Ordinal) { ConstFactWriter.UnseenTarget };
        var chains = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach(var field in file.ConstFields)
        {
            if(field.MayBeNeededUnseen)
                unknown.UnionWith(field.Keys);
        }

        AddChains(chains, file);
        FollowChains(needed, chains);

        // what a field of unknown need is made of is as unknown as the field
        FollowChains(unknown, chains);

        AddAnswers(file, needed, unknown);
    }

    // a need that is shown wins over one that is not known, and a field of unknown need gets no answer
    private static void AddAnswers(WalkedFile file, HashSet<string> needed, HashSet<string> unknown)
    {
        foreach(var field in file.ConstFields)
        {
            if(IsAnyIn(field, needed))
            {
                AddAnswer(field, true);
            }
            else if(!IsAnyIn(field, unknown))
            {
                AddAnswer(field, false);
            }
        }
    }

    private static void AddAnswer(PendingConstField field, bool needed)
    {
        field.Properties.Add(new Property(FieldType.NeededAsConstant, PropertyKind.Meaning, PropertyValue.FromBoolean(needed)));
    }

    // adds to the keys every field that the initializers of their fields name, through any number of const fields
    private static void FollowChains(HashSet<string> keys, Dictionary<string, List<string>> chains)
    {
        var pending = new Queue<string>(keys);

        while(pending.Count > 0)
        {
            if(!chains.TryGetValue(pending.Dequeue(), out var named))
                continue;

            foreach(var key in named)
            {
                if(keys.Add(key))
                    pending.Enqueue(key);
            }
        }
    }

    private static void AddChains(Dictionary<string, List<string>> chains, WalkedFile file)
    {
        foreach(var chain in file.ConstChains)
        {
            if(!chains.TryGetValue(chain.Holder, out var names))
            {
                names = new List<string>();
                chains[chain.Holder] = names;
            }

            names.Add(chain.Named);
        }
    }

    private static bool IsAnyIn(PendingConstField field, HashSet<string> keys)
    {
        foreach(var key in field.Keys)
        {
            if(keys.Contains(key))
                return true;
        }

        return false;
    }
}