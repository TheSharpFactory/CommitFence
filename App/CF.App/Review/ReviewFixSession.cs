using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Review;

namespace CF.App.Review;

/// <summary>Keeps finding state and file-wide previews while the same review is displayed or filtered.</summary>
internal sealed class ReviewFixSession
{
    private readonly Dictionary<FixPreviewKey, Task<FixAnswer>> _previews = new Dictionary<FixPreviewKey, Task<FixAnswer>>();
    // Windows paths are case-insensitive when deciding which findings a file-wide fix covered.
    private readonly Dictionary<string, HashSet<Finding>> _applied = new Dictionary<string, HashSet<Finding>>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    public Dictionary<Finding, FindingViewModel> Models { get; } = new Dictionary<Finding, FindingViewModel>();

    public int RecordFix(Fix fix, ReviewResult result)
    {
        var covered = new HashSet<Finding>();

        // a finding is fixed only by a fix made from the text it was judged on: the places of a fix are lines of that text
        foreach(var finding in result.Findings)
        {
            if(CoversFinding(fix, finding) && fix.Covers(finding) && FixInput.IsReviewedText(fix, result.SourceOf(finding)))
                covered.Add(finding);
        }

        _applied[fix.File] = covered;
        foreach(var entry in Models)
        {
            UpdateFinding(entry.Key, entry.Value);
        }

        return covered.Count;
    }

    private bool CoversFinding(Fix fix, Finding finding)
    {
        return _applied.Comparer.Equals(finding.File, fix.File)
            && string.CompareOrdinal(finding.RuleId, fix.RuleId) == 0;
    }

    public void UpdateFinding(Finding finding, FindingViewModel model)
    {
        if(finding.File != null && _applied.TryGetValue(finding.File, out var covered))
            model.FileWasFixed(covered.Contains(finding));
    }

    public bool WasFileFixed(string file)
    {
        return file != null && _applied.ContainsKey(file);
    }

    public Task<FixAnswer> PrepareAsync(ReviewFixQueue queue, FixRequest request, Func<bool> wasFileFixed)
    {
        var key = new FixPreviewKey(request);

        if(!_previews.TryGetValue(key, out var answer))
        {
            answer = queue.PrepareAsync(request, wasFileFixed);
            _previews.Add(key, answer);
        }

        return answer;
    }
}