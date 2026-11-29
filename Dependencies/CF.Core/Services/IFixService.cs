using CF.Core.Fixes;

namespace CF.Core.Services;

/// <summary>Prepares and applies file-wide fixes on request.</summary>
public interface IFixService
{
    /// <summary>Previews a fix without touching the working folder.</summary>
    /// <param name="request">The finding and reviewed tree to use for the preview.</param>
    /// <returns>The preview or the reason a fix is unavailable.</returns>
    FixAnswer SuggestFix(FixRequest request);

    /// <summary>Applies the preview if the working file still matches the reviewed file.</summary>
    /// <param name="fix">The preview to apply to the working file.</param>
    /// <returns>Whether the fix could be applied.</returns>
    FixApplied ApplyFix(Fix fix);
}