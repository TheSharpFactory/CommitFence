using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CF.Core.Code;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.Meaning;

/// <summary>Indexes C# switch facts by location and keeps them for the lifetime of the answers they belong to.</summary>
internal sealed class SwitchFacts
{
    private static readonly ConditionalWeakTable<MeaningAnswers, SwitchFacts> _answers = new ConditionalWeakTable<MeaningAnswers, SwitchFacts>();

    private readonly Dictionary<string, Dictionary<long, List<string>>> _files = new Dictionary<string, Dictionary<long, List<string>>>(ToolchainPaths.Comparer);

    /// <summary>Indexes each unit's switches, in build order when a file was compiled more than once.</summary>
    public SwitchFacts(IReadOnlyList<UnitFacts> units)
    {
        foreach(var unit in units)
        {
            foreach(var fact in unit.Switches)
            {
                Add(fact);
            }
        }
    }

    /// <summary>Attaches the index to its C# build answers.</summary>
    public static void Keep(MeaningAnswers answers, SwitchFacts facts)
    {
        _answers.Add(answers, facts);
    }

    /// <summary>Gets the switch index for this set of build answers, if it has one.</summary>
    public static SwitchFacts For(MeaningAnswers answers)
    {
        return _answers.TryGetValue(answers, out var facts) ? facts : null;
    }

    /// <summary>
    /// The governing kinds of the switch at a statement's start, each distinct kind once in a fixed (ordinal) order;
    /// nothing when no build compiled that switch. Builds of one file disagree when a symbol changes the type switched on.
    /// </summary>
    public IReadOnlyList<string> FindKinds(string file, SourceSpan span)
    {
        var kinds = new List<string>();

        if(!_files.TryGetValue(file, out var inFile) || !inFile.TryGetValue(KeyOf(span.StartLine, span.StartColumn), out var found))
            return kinds;

        kinds.AddRange(found);
        kinds.Sort(StringComparer.Ordinal);
        return kinds;
    }

    private void Add(SwitchFact fact)
    {
        if(!_files.TryGetValue(fact.File, out var inFile))
        {
            inFile = new Dictionary<long, List<string>>();
            _files[fact.File] = inFile;
        }

        var key = KeyOf(fact.Start.Line, fact.Start.Column);

        if(!inFile.TryGetValue(key, out var kinds))
        {
            kinds = new List<string>();
            inFile[key] = kinds;
        }

        if(!kinds.Contains(fact.GoverningKind))
            kinds.Add(fact.GoverningKind);
    }

    private static long KeyOf(int line, int column)
    {
        return ((long)line << 32) | (uint)column;
    }
}