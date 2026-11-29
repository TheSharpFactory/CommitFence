using System.Collections.Frozen;

namespace CF.App.Review;

/// <summary>Orders panel rows by position in the findings list, leaving ungrouped files in path order.</summary>
internal sealed class PanelFileOrder
{
    private readonly FrozenDictionary<string, int> _rank;

    public PanelFileOrder(FrozenDictionary<string, int> rank)
    {
        _rank = rank;
    }

    public int Compare(PanelFileViewModel left, PanelFileViewModel right)
    {
        return RankOf(left).CompareTo(RankOf(right));
    }

    private int RankOf(PanelFileViewModel file)
    {
        return file.Group == null ? int.MaxValue : _rank[file.Path];
    }
}