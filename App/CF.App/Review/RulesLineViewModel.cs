using System.Collections.Generic;

namespace CF.App.Review;

/// <summary>
/// What a push would meet in numbers, said before a review: the rules that are on, as the filter of Rules counts them. Nothing is
/// known while the rules are not read.
/// </summary>
internal sealed class RulesLineViewModel
{
    private readonly RulesOn _counts;

    public RulesLineViewModel(RulesOn counts)
    {
        _counts = counts;
    }

    /// <summary>Whether the rules are read, so that the counts mean something.</summary>
    public bool IsKnown
    {
        get { return _counts != null; }
    }

    public string ReadyText
    {
        get
        {
            if(_counts == null || (_counts.Blocks == 0 && _counts.Warns == 0))
                return "No rule is on";

            var total = _counts.Blocks + _counts.Warns;
            var parts = new List<string>();

            if(_counts.Blocks > 0)
                parts.Add(_counts.Blocks == 1 ? "1 blocks a push" : $"{_counts.Blocks} block a push");

            if(_counts.Warns > 0)
                parts.Add(_counts.Warns == 1 ? "1 only warns" : $"{_counts.Warns} only warn");

            return $"{total} {(total == 1 ? "rule" : "rules")} on: {string.Join(", ", parts)}";
        }
    }

    /// <summary>
    /// The same count said neutrally, for a review that is not of a push: "7 rules on: 4 block, 3 only warn".
    /// </summary>
    public string NeutralText
    {
        get
        {
            if(_counts == null || (_counts.Blocks == 0 && _counts.Warns == 0))
                return "No rule is on";

            var total = _counts.Blocks + _counts.Warns;
            var parts = new List<string>();

            if(_counts.Blocks > 0)
                parts.Add(_counts.Blocks == 1 ? "1 blocks" : $"{_counts.Blocks} block");

            if(_counts.Warns > 0)
                parts.Add(_counts.Warns == 1 ? "1 only warns" : $"{_counts.Warns} only warn");

            return $"{total} {(total == 1 ? "rule" : "rules")} on: {string.Join(", ", parts)}";
        }
    }

    public bool HasBlock
    {
        get
        {
            return _counts != null && _counts.Blocks > 0;
        }
    }

    public bool HasWarn
    {
        get
        {
            return _counts != null && _counts.Warns > 0;
        }
    }

    public bool HasNoRuleOn
    {
        get
        {
            return _counts != null && _counts.Blocks == 0 && _counts.Warns == 0;
        }
    }

    public string BlockText
    {
        get
        {
            var count = _counts == null ? 0 : _counts.Blocks;

            return count == 1 ? "1 rule blocks a push" : $"{count} rules block a push";
        }
    }

    public string WarnText
    {
        get
        {
            var count = _counts == null ? 0 : _counts.Warns;

            return count == 1 ? "1 only warns" : $"{count} only warn";
        }
    }
}