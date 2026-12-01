using System.Collections.Generic;

namespace CF.Analysis.Fixing;

/// <summary>
/// One pass over a walked text: decides and writes for each place that breaks the rule, and takes the changes that do not
/// touch one another.
/// </summary>
internal sealed class FixPass
{
    private readonly FixWalk _walk;
    private readonly FixContext _context;
    private readonly PassResult _result = new PassResult();

    private FixPass(FixWalk walk, FixContext context)
    {
        _walk = walk;
        _context = context;
    }

    /// <summary>
    /// Runs the pass. A place the fix cannot change is noted with its reason; a place whose changes touch a change already
    /// taken waits for the next pass.
    /// </summary>
    /// <param name="walk">The text now, walked.</param>
    /// <param name="context">What every pass shares.</param>
    public static PassResult Run(FixWalk walk, FixContext context)
    {
        var pass = new FixPass(walk, context);

        foreach(var place in BrokenPlaces.Find(walk, context.Input.Rule))
        {
            var originalStart = context.Trail.ToOriginal(place.Start);

            if(!context.IsLeftAlone(originalStart))
                pass.Handle(place, originalStart);
        }

        return pass._result;
    }

    // The place is decided, written and checked for directives; then taken, or noted with the reason it was not.
    private void Handle(BrokenPlace place, int originalStart)
    {
        var write = Prepare(place);

        if(!write.IsWritten)
        {
            _context.Reasons.Note(originalStart, write.Reason);

            return;
        }

        var edits = TextEditing.Sorted(write.Edits);
        var problem = Problem(edits);

        if(problem != null)
        {
            _context.Reasons.Note(originalStart, problem);

            return;
        }

        if(TextEditing.TouchesAny(edits, _result.Edits))
        {
            _context.Reasons.Note(originalStart, RunReasons.RanOutOfPasses());

            return;
        }

        var taken = new TakenPlace(place.Artifact, originalStart, write);

        _context.Reasons.Forget(originalStart);
        _result.Take(taken, edits);
        _context.Taken.Add(taken);
    }

    private PlaceWrite Prepare(BrokenPlace place)
    {
        var node = _walk.FindNode(place.Artifact);

        if(node == null)
            return PlaceWrite.Refused(RunReasons.NotFoundAgain());

        var input = _context.Input;
        var spot = new Place(place.Artifact, _walk.Text, node)
        {
            Model = _walk.Model
        };
        var decision = FixDecider.Decide(input.Rule, place.Need, spot, input.Writers);

        if(!decision.IsFix)
            return PlaceWrite.Refused(decision.Reason);

        return PlaceWriting.Write(decision, spot);
    }

    private string Problem(IReadOnlyList<TextEdit> edits)
    {
        if(edits.Count == 0)
            return RunReasons.ChangesNothing();

        if(TextEditing.TouchEachOther(edits))
            return RunReasons.ChangesOverlap();

        if(DirectiveGuard.IsBeside(_walk, edits))
            return RunReasons.BesideDirective();

        return null;
    }
}