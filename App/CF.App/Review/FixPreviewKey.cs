using CF.Core.Fixes;

namespace CF.App.Review;

/// <summary>The file and the rule that identify a shared file-wide fix preview.</summary>
internal readonly record struct FixPreviewKey
{
    public FixPreviewKey(FixRequest request)
    {
        File = request.File;
        Rule = request.RuleId;
    }

    public string File { get; }

    public string Rule { get; }
}