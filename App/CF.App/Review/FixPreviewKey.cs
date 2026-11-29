using CF.Core.Fixes;

namespace CF.App.Review;

/// <summary>The review tree and finding fields that identify a shared file-wide fix preview.</summary>
internal readonly record struct FixPreviewKey
{
    public FixPreviewKey(FixRequest request)
    {
        Tree = request.Tree;
        File = request.Finding.File;
        Rule = request.Finding.RuleId;
        Project = request.Finding.ProjectFile;
        Framework = request.Finding.BuildFramework;
    }

    public string Tree { get; }

    public string File { get; }

    public string Rule { get; }

    public string Project { get; }

    public string Framework { get; }
}