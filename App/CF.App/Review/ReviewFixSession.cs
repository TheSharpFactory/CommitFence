using CF.Core.Findings;
using CF.Core.Fixes;

namespace CF.App.Review;

/// <summary>Keeps finding state and file-wide previews while the same review is displayed or filtered.</summary>
internal sealed class ReviewFixSession
{
    private readonly Dictionary<(string Tree, string? File, string Rule, string? Project, string? Framework), Task<FixAnswer>> _previews = new();
    private readonly Dictionary<string, (string RuleId, int FixedCount)> _applied = new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    public Dictionary<Finding, FindingViewModel> Models { get; } = new Dictionary<Finding, FindingViewModel>();

    public int RecordFix(Fix fix, IReadOnlyList<Finding> findings)
    {
        var fixedCount = findings.Count(finding => _applied.Comparer.Equals(finding.File, fix.File) && finding.RuleId == fix.RuleId);
        _applied[fix.File] = (fix.RuleId, fixedCount);
        foreach(var (finding, model) in Models)
            UpdateFinding(finding, model);

        return fixedCount;
    }

    public int FixedCountFor(string file)
    {
        return _applied.TryGetValue(file, out var applied) ? applied.FixedCount : 0;
    }

    public void UpdateFinding(Finding finding, FindingViewModel model)
    {
        if(finding.File != null && _applied.TryGetValue(finding.File, out var applied))
            model.FileWasFixed(applied.RuleId == finding.RuleId);
    }

    public Task<FixAnswer> PrepareAsync(ReviewFixQueue queue, FixRequest request)
    {
        var finding = request.Finding;
        var key = (request.Tree, finding.File, finding.RuleId, finding.ProjectFile, finding.BuildFramework);
        if(!_previews.TryGetValue(key, out var answer))
        {
            answer = queue.PrepareAsync(request, () => finding.File != null && _applied.ContainsKey(finding.File));
            _previews.Add(key, answer);
        }

        return answer;
    }
}
