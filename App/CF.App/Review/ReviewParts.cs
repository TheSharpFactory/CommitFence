using System;
using CF.App.Shell;
using CF.Core.Ports;
using CF.Core.Services;

namespace CF.App.Review;

/// <summary>
/// What the Review screen is made of: the services it reviews with, the folder that is open, how it opens a rule, and what it
/// does with an error nobody expected.
/// </summary>
internal sealed class ReviewParts
{
    /// <summary>The service that finds the scope of a review and reviews it.</summary>
    public IReviewService Review { get; init; }

    /// <summary>The clock the verdicts and "Check again" tell the time by.</summary>
    public IClock Clock { get; init; }

    /// <summary>The folder that is open.</summary>
    public OpenedFolder Folder { get; init; }

    /// <summary>Opens a rule on the Rules screen, by its id.</summary>
    public Action<string> ShowRule { get; init; }

    /// <summary>The service that previews and applies fixes; null when fixes are not offered.</summary>
    public IFixService Fixes { get; init; }

    /// <summary>Writes an error nobody expected to the crash log and gives back the words for the person.</summary>
    public ErrorReport Errors { get; init; }
}