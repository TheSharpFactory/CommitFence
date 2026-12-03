using CF.Core.Fixes;
using CF.Core.Rules;

namespace CF.Core.Services;

/// <summary>Prepares and applies fixes of one rule in one file, on request.</summary>
public interface IFixService
{
    /// <summary>Whether a fix is worth looking for in code that breaks the rule, from the rule alone: no file is read.</summary>
    /// <param name="rule">The rule.</param>
    /// <returns>True when the language of the rule has a fix for it.</returns>
    bool CanFix(RuleDefinition rule);

    /// <summary>
    /// Prepares the fix of a rule in a file, from the working file as it is now, without touching it: the file is read once.
    /// </summary>
    /// <param name="request">The repository, the rule and the file.</param>
    /// <returns>The fix, or the sentence that says why there is none.</returns>
    FixAnswer SuggestFix(FixRequest request);

    /// <summary>Applies the preview if the working file still matches the file the fix was made from.</summary>
    /// <param name="fix">The preview to apply to the working file.</param>
    /// <returns>Whether the fix could be applied.</returns>
    FixApplied ApplyFix(Fix fix);
}