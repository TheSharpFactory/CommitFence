using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CF.Core.Code;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The const field declarations of every unit of one review and whether each is needed as a constant, by file, kept
/// beside the answers they came with.
/// </summary>
internal sealed class ConstFieldFacts
{
    private static readonly ConditionalWeakTable<MeaningAnswers, ConstFieldFacts> _answers = new ConditionalWeakTable<MeaningAnswers, ConstFieldFacts>();

    private readonly Dictionary<string, Dictionary<long, bool>> _files = new Dictionary<string, Dictionary<long, bool>>(ToolchainPaths.Comparer);

    /// <summary>Indexes each unit's const field facts: a field is needed when any build of its file needs it.</summary>
    public ConstFieldFacts(IReadOnlyList<UnitFacts> units)
    {
        foreach(var unit in units)
        {
            foreach(var fact in unit.ConstFields)
            {
                Add(fact);
            }
        }
    }

    /// <summary>Attaches the index to its C# build answers.</summary>
    public static void Keep(MeaningAnswers answers, ConstFieldFacts facts)
    {
        _answers.Add(answers, facts);
    }

    /// <summary>Gets the index for this set of build answers, if it has one.</summary>
    public static ConstFieldFacts For(MeaningAnswers answers)
    {
        return _answers.TryGetValue(answers, out var facts) ? facts : null;
    }

    /// <summary>Whether the const field declaration that starts here is needed as a constant, or nothing when no build compiled it.</summary>
    public bool? FindNeeded(string file, SourceSpan span)
    {
        if(!_files.TryGetValue(file, out var inFile))
            return null;

        if(inFile.TryGetValue(KeyOf(span.StartLine, span.StartColumn), out var needed))
            return needed;

        return null;
    }

    private void Add(ConstFieldFact fact)
    {
        if(!_files.TryGetValue(fact.File, out var inFile))
        {
            inFile = new Dictionary<long, bool>();
            _files[fact.File] = inFile;
        }

        var key = KeyOf(fact.Start.Line, fact.Start.Column);

        inFile.TryGetValue(key, out var known);
        inFile[key] = known || fact.NeededAsConstant;
    }

    private static long KeyOf(int line, int column)
    {
        return ((long)line << 32) | (uint)column;
    }
}