namespace CF.Analysis.Fixing;

/// <summary>
/// Asks the writer of each step of a decision to write, and gathers the answers.
/// </summary>
internal static class PlaceWriting
{
    /// <summary>Writes every step of the decision at the place; one step that does not write stops the whole place.</summary>
    /// <param name="decision">The decision, which has steps.</param>
    /// <param name="place">The place.</param>
    public static PlaceWrite Write(FixDecision decision, Place place)
    {
        var write = PlaceWrite.Started();

        foreach(var step in decision.Steps)
        {
            var result = WriteStep(step, place);

            if(!result.IsWritten)
                return PlaceWrite.Refused(result.Reason);

            write.Add(result);

            NoteName(write, step);

            if(step.Writer != null)
            {
                write.Values.Add(new WrittenValue(step.Writer.Property, step.Value.Value));
            }
            else
            {
                write.NotePlainForm();
            }
        }

        return write;
    }

    private static void NoteName(PlaceWrite write, FixStep step)
    {
        if(step.Writer is IOwnNameProof writerProof)
        {
            write.NoteOwnNameProof(writerProof);

            return;
        }

        if(step.PlainForm is IOwnNameProof plainFormProof)
        {
            write.NoteOwnNameProof(plainFormProof);

            return;
        }

        if(step.Writer is INameRewriting || step.PlainForm is INameRewriting)
            write.NoteNameRewritten();
    }

    private static WriteResult WriteStep(FixStep step, Place place)
    {
        if(step.Writer != null)
            return step.Writer.Write(place, step.Value.Value);

        return step.PlainForm.WriteWithout(place);
    }
}