using System.Collections.Generic;
using CF.Core.Fixes;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// One run of a fix: a rule and a text in, the fixed and proven text out. The text is walked, each place that breaks the rule
/// is changed by the writers, the changes that do not touch one another are made, and the new text is walked again, up to five
/// passes. The proofs then run on the final text against the original; when one fails, the original text comes back.
/// </summary>
internal sealed class FixRun
{
    private static int MaxPasses { get; } = 5;

    private readonly FixInput _input;

    public FixRun(FixInput input)
    {
        _input = input;
    }

    /// <summary>Runs the fix.</summary>
    public FixedCode Run()
    {
        if(!BrokenPlaces.IsCSharp(_input.Rule))
            return Answer(_input.Text, new List<int>(), new List<PlaceNotFixed>(), new List<string>());

        var tree = FixParsing.Parse(_input.Text, SourceCodeKind.Regular);
        var switched = FixParsing.FirstIfDirective(tree);

        if(switched >= 0)
            return Stopped(tree, switched, RunReasons.SwitchedBySymbol());

        if(!TryKindOf(tree, out var kind))
            return Stopped(tree, FixParsing.FirstError(tree).Location.SourceSpan.Start, RunReasons.DoesNotParse());

        return Fix(kind);
    }

    private FixedCode Fix(SourceCodeKind kind)
    {
        var original = FixWalker.Walk(_input.Text, kind, _input);
        var context = new FixContext(_input, original);
        var current = original;
        var failure = (string)null;

        for(var i = 0; i < MaxPasses; i++)
        {
            var result = FixPass.Run(current, context);

            if(result.Edits.Count == 0)
                break;

            var edits = TextEditing.Sorted(result.Edits);
            var text = TextEditing.Apply(current.Text, edits);

            failure = SyntaxProof.Check(FixParsing.Parse(text, kind));

            if(failure != null)
                break;

            context.Trail.Add(new PositionMap(edits));
            current = FixWalker.Walk(text, kind, _input);
        }

        if(context.Taken.Count == 0)
            return Answer(_input.Text, new List<int>(), Remaining(context, current).ToAnswer(original), new List<string>());

        if(failure == null)
            failure = FixProofs.Check(new ProofInput { Original = original, Fixed = current, Context = context });

        if(failure != null)
            return Rejected(context, current, failure);

        return Succeeded(context, current);
    }

    private static FixedCode Succeeded(FixContext context, FixWalk current)
    {
        var starts = new List<int>();
        var effects = new List<string>();

        foreach(var place in context.Taken)
        {
            if(!starts.Contains(place.OriginalStart))
                starts.Add(place.OriginalStart);

            foreach(var effect in place.Write.Effects)
            {
                if(!Has(effects, effect))
                    effects.Add(effect);
            }
        }

        starts.Sort();

        var lines = new List<int>();

        foreach(var start in starts)
        {
            lines.Add(context.Original.LineOf(start));
        }

        return Answer(current.Text, lines, Remaining(context, current).ToAnswer(context.Original), effects);
    }

    private static bool Has(List<string> sentences, string sentence)
    {
        foreach(var known in sentences)
        {
            if(string.CompareOrdinal(known, sentence) == 0)
                return true;
        }

        return false;
    }

    // Nothing is fixed: the original text comes back, and every place that was to be fixed has the reason of the proof.
    private FixedCode Rejected(FixContext context, FixWalk current, string failure)
    {
        var places = Remaining(context, current);

        foreach(var place in context.Taken)
        {
            places.Note(place.OriginalStart, failure);
        }

        return Answer(_input.Text, new List<int>(), places.ToAnswer(context.Original), new List<string>());
    }

    // The places still breaking the rule in the text now, each with the reason of its last decision.
    private static NotFixedPlaces Remaining(FixContext context, FixWalk current)
    {
        var places = new NotFixedPlaces();

        foreach(var place in BrokenPlaces.Find(current, context.Input.Rule))
        {
            var start = context.Trail.ToOriginal(place.Start);

            if(context.IsLeftAlone(start))
                continue;

            var reason = context.Reasons.Find(start);

            places.Note(start, reason == null ? RunReasons.StillBroken() : reason);
        }

        return places;
    }

    private bool TryKindOf(SyntaxTree regular, out SourceCodeKind kind)
    {
        kind = SourceCodeKind.Regular;

        if(FixParsing.FirstError(regular) == null)
            return true;

        if(!_input.IsFragment)
            return false;

        kind = SourceCodeKind.Script;

        return FixParsing.FirstError(FixParsing.Parse(_input.Text, SourceCodeKind.Script)) == null;
    }

    private FixedCode Stopped(SyntaxTree tree, int position, string reason)
    {
        var point = FixParsing.PointOf(tree, position);
        var places = new List<PlaceNotFixed>
        {
            new PlaceNotFixed(point.Line, point.Column, reason)
        };

        return Answer(_input.Text, new List<int>(), places, new List<string>());
    }

    private static FixedCode Answer(string text, IReadOnlyList<int> fixedLines, IReadOnlyList<PlaceNotFixed> notFixed, IReadOnlyList<string> changes)
    {
        return new FixedCode
        {
            Text = text,
            Fixed = fixedLines,
            NotFixed = notFixed,
            Changes = changes
        };
    }
}