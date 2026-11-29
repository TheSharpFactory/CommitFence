using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CF.App.Review;

/// <summary>
/// The page of the Review screen as one flat list: the head, then each file's line followed by its findings while it is open, then
/// the tail.
/// </summary>
internal sealed class ReviewItemList
{
    private readonly ReviewListItemViewModel _head;
    private readonly ReviewListItemViewModel _tail;

    public ReviewItemList(ReviewListItemViewModel head, ReviewListItemViewModel tail)
    {
        _head = head;
        _tail = tail;
        Items.Add(head);
        Items.Add(tail);
    }

    /// <summary>The entries the page shows, in order.</summary>
    public ObservableCollection<ReviewListItemViewModel> Items { get; } = new ObservableCollection<ReviewListItemViewModel>();

    /// <summary>
    /// Makes the list match the files: the rows that stay are kept (and so are their controls), the others come and go.
    /// </summary>
    public void Sync(IReadOnlyList<FileGroupViewModel> groups)
    {
        var desired = new List<ReviewListItemViewModel>(groups.Count + 2) { _head };

        foreach(var group in groups)
        {
            desired.Add(group);
            if(group.IsOpen)
                desired.AddRange(group.Findings);
        }

        desired.Add(_tail);

        for(var i = 0; i < desired.Count; i++)
        {
            if(i < Items.Count && ReferenceEquals(Items[i], desired[i]))
                continue;

            var existing = IndexOfFrom(desired[i], i + 1);

            if(existing > i)
            {
                Items.Move(existing, i);
            }
            else
            {
                Items.Insert(i, desired[i]);
            }
        }

        while(Items.Count > desired.Count)
            Items.RemoveAt(Items.Count - 1);
    }

    private int IndexOfFrom(ReviewListItemViewModel item, int start)
    {
        for(var index = start; index < Items.Count; index++)
        {
            if(ReferenceEquals(Items[index], item))
                return index;
        }

        return -1;
    }
}