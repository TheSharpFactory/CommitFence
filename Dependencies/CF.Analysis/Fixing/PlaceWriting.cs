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

            if(step.Writer is INameRewriting || step.PlainForm is INameRewriting)
                write.NoteNameRewritten();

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

    private static WriteResult WriteStep(FixStep step, Place place)
    {
        if(step.Writer != null)
            return step.Writer.Write(place, step.Value.Value);

        return step.PlainForm.WriteWithout(place);
    }
}