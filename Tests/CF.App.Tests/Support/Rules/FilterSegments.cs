using System;
using System.Collections.Generic;
using CF.App.Rules;
using Xunit;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// The segments of the effect filter on the Rules screen, found by the effect they show.
/// </summary>
internal static class FilterSegments
{
    /// <summary>
    /// The one segment for the effect; the test fails when there is none or more than one.
    /// </summary>
    public static FilterSegmentViewModel OnlyFor(IReadOnlyList<FilterSegmentViewModel> segments, RuleFilter filter)
    {
        var matches = new List<FilterSegmentViewModel>();

        foreach(var segment in segments)
        {
            if(segment.Filter == filter)
                matches.Add(segment);
        }

        return Assert.Single(matches);
    }

    /// <summary>
    /// The first segment for the effect, as a person finds it from the left.
    /// </summary>
    public static FilterSegmentViewModel FirstFor(IReadOnlyList<FilterSegmentViewModel> segments, RuleFilter filter)
    {
        foreach(var segment in segments)
        {
            if(segment.Filter == filter)
                return segment;
        }

        throw new InvalidOperationException("The filter has no segment for " + filter + ".");
    }
}