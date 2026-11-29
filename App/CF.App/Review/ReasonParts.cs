using System;

namespace CF.App.Review;

/// <summary>
/// What one reason a review could not check is made of: what it is about, what failed, the message, whether it starts open, and
/// how Doctor is opened.
/// </summary>
internal sealed class ReasonParts
{
    public string About { get; init; }

    public string Failed { get; init; }

    public string Message { get; init; }

    public bool StartsOpen { get; init; }

    public Action OpenDoctor { get; init; }
}