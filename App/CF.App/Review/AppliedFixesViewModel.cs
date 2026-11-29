using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CF.App.Review;

/// <summary>
/// The fixes applied to the files since the last review ran, and the findings they cover: the line under the verdict that says
/// the verdict is out of date until the next review.
/// </summary>
internal sealed partial class AppliedFixesViewModel : ObservableObject
{
    private int _fixedFindings;

    /// <summary>How many fixes were applied since the last review ran.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAny), nameof(Text))]
    public partial int Count { get; private set; }

    public bool HasAny
    {
        get { return Count > 0; }
    }

    public string Text
    {
        get
        {
            var findings = _fixedFindings == 1 ? "finding" : "findings";

            return Count == 1
                ? string.Create(CultureInfo.InvariantCulture, $"1 fix applied to your files, covering {_fixedFindings} {findings}. It is not committed yet: review again to update this verdict.")
                : string.Create(CultureInfo.InvariantCulture, $"{Count} fixes applied to your files, covering {_fixedFindings} {findings}. They are not committed yet: review again to update this verdict.");
        }
    }

    /// <summary>Counts one more fix, which covered this many findings.</summary>
    public void Add(int covered)
    {
        _fixedFindings += covered;
        Count++;
    }

    /// <summary>Starts counting again, as a new review does.</summary>
    public void Reset()
    {
        _fixedFindings = 0;
        Count = 0;
    }
}