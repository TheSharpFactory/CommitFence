using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CF.Core.Code;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The facts about constructs of every unit of one review, by file, kept beside the answers they came with.
/// </summary>
internal sealed class ConstructFacts
{
    private static readonly ConditionalWeakTable<MeaningAnswers, ConstructFacts> _answers = new ConditionalWeakTable<MeaningAnswers, ConstructFacts>();
    private static readonly IReadOnlyList<string> _none = new List<string>();

    private readonly Dictionary<string, Dictionary<long, List<ConstructFact>>> _files = new Dictionary<string, Dictionary<long, List<ConstructFact>>>(ToolchainPaths.Comparer);

    /// <summary>Indexes each unit's construct facts.</summary>
    public ConstructFacts(IReadOnlyList<UnitFacts> units)
    {
        foreach(var unit in units)
        {
            foreach(var fact in unit.Constructs)
            {
                Add(fact);
            }
        }
    }

    /// <summary>Attaches the index to its C# build answers.</summary>
    public static void Keep(MeaningAnswers answers, ConstructFacts facts)
    {
        _answers.Add(answers, facts);
    }

    /// <summary>Gets the index for this set of build answers, if it has one.</summary>
    public static ConstructFacts For(MeaningAnswers answers)
    {
        return _answers.TryGetValue(answers, out var facts) ? facts : null;
    }

    /// <summary>
    /// What the builds say of the construct of this kind that starts here: each distinct word once, in a fixed (ordinal)
    /// order. Nothing when no build compiled the construct.
    /// </summary>
    public IReadOnlyList<string> Find(string file, SourceSpan span, string kind)
    {
        if(!_files.TryGetValue(file, out var inFile) || !inFile.TryGetValue(KeyOf(span.StartLine, span.StartColumn), out var facts))
            return _none;

        var values = new List<string>();

        foreach(var fact in facts)
        {
            if(fact.Kind == kind && !values.Contains(fact.Value))
                values.Add(fact.Value);
        }

        values.Sort(StringComparer.Ordinal);
        return values;
    }

    private void Add(ConstructFact fact)
    {
        if(!_files.TryGetValue(fact.File, out var inFile))
        {
            inFile = new Dictionary<long, List<ConstructFact>>();
            _files[fact.File] = inFile;
        }

        var key = KeyOf(fact.Start.Line, fact.Start.Column);

        if(!inFile.TryGetValue(key, out var facts))
        {
            facts = new List<ConstructFact>();
            inFile[key] = facts;
        }

        facts.Add(fact);
    }

    private static long KeyOf(int line, int column)
    {
        return ((long)line << 32) | (uint)column;
    }
}