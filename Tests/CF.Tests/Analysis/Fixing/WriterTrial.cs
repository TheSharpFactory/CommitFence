using System.Collections.Generic;
using CF.Analysis.Fixing;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// One pass of a fix over a text, with the writers of the product, for a writer the run does not yet carry to the end: the
/// places are decided and written as the run does, the changes are checked as the run checks them, the text is made, and the
/// proofs of syntax and of tokens are run on it.
/// </summary>
internal sealed class WriterTrial
{
    private WriterTrial(string text)
    {
        Text = text;
        Reasons = new List<string>();
    }

    /// <summary>The text after the pass: the same text when no place was written or a proof stopped it.</summary>
    public string Text { get; private set; }

    /// <summary>The reason of each place that was not written, in the order of the places.</summary>
    public List<string> Reasons { get; }

    /// <summary>How many places were written.</summary>
    public int Written { get; private set; }

    /// <summary>The reason the proofs of syntax and of tokens stopped the text; nothing when they passed.</summary>
    public string ProofReason { get; private set; }

    /// <summary>Runs one pass for the rule over the text.</summary>
    public static WriterTrial Run(string text, RuleDefinition rule)
    {
        var trial = new WriterTrial(text);
        var input = new FixInput
        {
            Text = text,
            FilePath = FixRunSupport.SamplePath,
            Rule = rule,
            LinesToLeaveAlone = new List<int>(),
            ActiveRules = new List<RuleDefinition>(),
            Writers = ProductWriters.Catalog
        };
        var original = FixWalker.Walk(text, SourceCodeKind.Regular, input);
        var context = new FixContext(input, original);
        var edits = new List<TextEdit>();

        foreach(var place in BrokenPlaces.Find(original, rule))
        {
            trial.Handle(place, original, context, edits);
        }

        if(edits.Count > 0)
            trial.Finish(original, context, edits);

        return trial;
    }

    private void Handle(BrokenPlace place, FixWalk original, FixContext context, List<TextEdit> edits)
    {
        var node = original.FindNode(place.Artifact);

        if(node == null)
        {
            Reasons.Add(RunReasons.NotFoundAgain());

            return;
        }

        var spot = new Place(place.Artifact, original.Text, node);
        var decision = FixDecider.Decide(context.Input.Rule, place.Need, spot, context.Input.Writers);

        if(!decision.IsFix)
        {
            Reasons.Add(decision.Reason);

            return;
        }

        var write = PlaceWriting.Write(decision, spot);

        if(!write.IsWritten)
        {
            Reasons.Add(write.Reason);

            return;
        }

        var sorted = TextEditing.Sorted(write.Edits);

        if(TextEditing.TouchEachOther(sorted))
        {
            Reasons.Add(RunReasons.ChangesOverlap());

            return;
        }

        if(DirectiveGuard.IsBeside(original, sorted))
        {
            Reasons.Add(RunReasons.BesideDirective());

            return;
        }

        edits.AddRange(sorted);
        context.Taken.Add(new TakenPlace(place.Artifact, place.Start, write));
        Written++;
    }

    private void Finish(FixWalk original, FixContext context, List<TextEdit> edits)
    {
        var text = TextEditing.Apply(original.Text, TextEditing.Sorted(edits));
        var tree = FixParsing.Parse(text, SourceCodeKind.Regular);

        ProofReason = SyntaxProof.Check(tree);

        if(ProofReason == null)
        {
            var fixedWalk = FixWalker.Walk(text, SourceCodeKind.Regular, context.Input);

            ProofReason = TokenProof.Check(new ProofInput { Original = original, Fixed = fixedWalk, Context = context });
        }

        Text = text;
    }
}