using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CF.Core.Changes;
using CF.Core.Findings;
using CF.Core.Fixes;

namespace CF.App.Review;

/// <summary>
/// What one finding of the Review screen is made of: the finding and the others of its file, its rule, the reviewed text of its
/// file, whether it starts open, how a rule is opened, the kind of review, what the review was asked to look at, the clipboard,
/// where its setting is, and its fix.
/// </summary>
internal sealed class FindingParts
{
    public Finding Finding { get; init; }

    public IEnumerable<Finding> FileFindings { get; init; }

    public RuleInfo Rule { get; init; }

    public string Content { get; init; }

    public CodeOrigin Origin { get; init; }

    public bool StartsOpen { get; init; }

    public Action<string> OpenRule { get; init; }

    public bool IsFolderReview { get; init; }

    /// <summary>
    /// What the result says the review was asked to look at, which words its prompt; nothing when the result does not say.
    /// </summary>
    public ScopeKind? Scope { get; init; }

    public Func<ITextClipboard> Clipboard { get; init; }

    /// <summary>
    /// The full path of the file on disk that holds the finding's setting; nothing when no file on disk may be opened for it.
    /// </summary>
    public string SettingFile { get; init; }

    /// <summary>
    /// The words that name the version of git the setting was read from, to follow the file's path; empty otherwise.
    /// </summary>
    public string SettingVersion { get; init; } = string.Empty;

    public ReviewFixQueue Fixes { get; init; }

    public Func<Task<FixAnswer>> Prepare { get; init; }
}