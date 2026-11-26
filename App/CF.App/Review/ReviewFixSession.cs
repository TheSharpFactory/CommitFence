using CF.Core.Findings;
using CF.Core.Fixes;

namespace CF.App.Review;

/// <summary>Keeps finding state and file-wide previews while the same review is displayed or filtered.</summary>
internal sealed class ReviewFixSession
{
    private readonly Dictionary<(string Tree, string? File, string Rule, string? Project, string? Framework), Task<FixAnswer>> _previews = new();

    public Dictionary<Finding, FindingViewModel> Models { get; } = new Dictionary<Finding, FindingViewModel>();

    public Task<FixAnswer> PrepareAsync(ReviewFixQueue queue, FixRequest request)
    {
        var finding = request.Finding;
        var key = (request.Tree, finding.File, finding.RuleId, finding.ProjectFile, finding.BuildFramework);
        if(!_previews.TryGetValue(key, out var answer))
        {
            answer = queue.PrepareAsync(request);
            _previews.Add(key, answer);
        }

        return answer;
    }
}
