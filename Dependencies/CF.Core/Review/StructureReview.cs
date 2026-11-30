using CF.Core.Structure;

namespace CF.Core.Review;

/// <summary>
/// Names the structure rules this version does not judge as not run.
/// </summary>
internal static class StructureReview
{
    private static string UnsupportedReason { get; } = "this version does not judge it yet";

    public static void ReportUnsupported(StructureRules rules, ReviewRun run)
    {
        if(rules.References != null && rules.References.Count > 0)
            run.AddNotRun("structure references", UnsupportedReason);

        if(rules.Layout != null && rules.Layout.Count > 0)
            run.AddNotRun("structure layout", UnsupportedReason);

        if(rules.Directions.NoCycles == true)
            run.AddNotRun("structure noCycles", UnsupportedReason);
    }
}