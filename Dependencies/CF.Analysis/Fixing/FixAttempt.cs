using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Fixing;

/// <summary>
/// One try at a fix: the text is walked, each place that breaks the rule and is not left alone is changed by the writers, the
/// changes that do not touch one another are made, and the new text is walked again, up to five passes. The proofs then run on
/// the final text against the original: first the proofs that name the places they refuse, then the proofs of the whole.
/// </summary>
internal sealed class FixAttempt
{
    private static int MaxPasses { get; } = 5;

    private readonly FixInput _input;
    private readonly SourceCodeKind _kind;

    /// <param name="input">What the fix is asked.</param>
    /// <param name="original">The original text, walked.</param>
    /// <param name="kind">Whether the text is read as a file or as a script.</param>
    /// <param name="excluded">The places to leave alone, each with its reason.</param>
    public FixAttempt(FixInput input, FixWalk original, SourceCodeKind kind, NotFixedPlaces excluded)
    {
        _input = input;
        _kind = kind;
        Context = new FixContext(input, original, excluded);
        Current = original;
        Refused = new NotFixedPlaces();
    }

    /// <summary>What the passes share, and what they took.</summary>
    public FixContext Context { get; }

    /// <summary>The text after the last pass, walked.</summary>
    public FixWalk Current { get; private set; }

    /// <summary>The reason a proof failed; nothing when every proof passed or nothing was changed.</summary>
    public string Failure { get; private set; }

    /// <summary>The places a proof named as the ones it refuses, each with its reason; none when no such proof failed.</summary>
    public NotFixedPlaces Refused { get; private set; }

    /// <summary>Runs the passes, and then the proofs when something was changed.</summary>
    public void Run()
    {
        var waiting = RunPasses();

        if(Context.Taken.Count == 0)
            return;

        if(Failure != null)
            return;

        var proofInput = new ProofInput { Original = Context.Original, Fixed = Current, Context = Context };

        Refused = FixProofs.Refused(proofInput);

        if(Refused.Count > 0)
        {
            Failure = Refused.FirstReason();

            return;
        }

        Failure = FixProofs.Check(proofInput);

        if(Failure != null)
            return;

        // A place still waiting after the last pass there is was not done in the passes there are.
        foreach(var key in waiting)
        {
            Context.Reasons.Note(key, RunReasons.RanOutOfPasses());
        }
    }

    // The places that waited in the last pass when every pass was made; nothing waits otherwise.
    private List<PlaceKey> RunPasses()
    {
        var waiting = new List<PlaceKey>();

        for(var i = 0; i < MaxPasses; i++)
        {
            var result = FixPass.Run(Current, Context);

            if(result.Edits.Count == 0)
                return new List<PlaceKey>();

            var edits = TextEditing.Sorted(result.Edits);
            var text = TextEditing.Apply(Current.Text, edits);

            Failure = SyntaxProof.Check(FixParsing.Parse(text, _kind));

            if(Failure != null)
                return new List<PlaceKey>();

            Context.Trail.Add(new PositionMap(edits));
            Context.Origins.Refresh();
            Current = FixWalker.Walk(text, _kind, _input);
            waiting = result.Waiting;
        }

        return waiting;
    }
}