using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CF.Core.Code;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The compiler warnings of every unit of one review, by file, kept beside the answers they came with.
/// </summary>
internal sealed class CompilerWarningFacts
{
    private static readonly ConditionalWeakTable<MeaningAnswers, CompilerWarningFacts> _answers = new ConditionalWeakTable<MeaningAnswers, CompilerWarningFacts>();
    private static readonly IReadOnlyList<CompilerWarningFact> _none = new List<CompilerWarningFact>();

    private readonly Dictionary<string, List<CompilerWarningFact>> _files = new Dictionary<string, List<CompilerWarningFact>>(ToolchainPaths.Comparer);

    public CompilerWarningFacts(IReadOnlyList<UnitFacts> units)
    {
        foreach(var unit in units)
        {
            foreach(var fact in unit.CompilerWarnings)
            {
                Add(fact);
            }
        }
    }

    public static void Keep(MeaningAnswers answers, CompilerWarningFacts facts)
    {
        _answers.Add(answers, facts);
    }

    public static CompilerWarningFacts For(MeaningAnswers answers)
    {
        return _answers.TryGetValue(answers, out var facts) ? facts : null;
    }

    public IReadOnlyList<CompilerWarningFact> Find(string file)
    {
        return _files.TryGetValue(file, out var facts) ? facts : _none;
    }

    private void Add(CompilerWarningFact fact)
    {
        if(!_files.TryGetValue(fact.File, out var facts))
        {
            facts = new List<CompilerWarningFact>();
            _files[fact.File] = facts;
        }

        if(!ContainsWarning(facts, fact))
            facts.Add(fact);
    }

    private static bool ContainsWarning(List<CompilerWarningFact> existing, CompilerWarningFact candidate)
    {
        foreach(var item in existing)
        {
            if(SameWarning(item, candidate))
                return true;
        }

        return false;
    }

    private static bool SameWarning(CompilerWarningFact left, CompilerWarningFact right)
    {
        return left.Span.StartLine == right.Span.StartLine
            && left.Span.StartColumn == right.Span.StartColumn
            && left.Span.EndLine == right.Span.EndLine
            && left.Span.EndColumn == right.Span.EndColumn
            && string.CompareOrdinal(left.Id, right.Id) == 0
            && string.CompareOrdinal(left.Message, right.Message) == 0;
    }
}