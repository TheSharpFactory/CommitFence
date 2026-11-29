using System.Collections.Generic;
using CF.App.Review;
using CF.Core.Code;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CF.App.Parts;

/// <summary>
/// One line of a file as the lines of a file show it: its number, its text (or its coloured runs), and whether it is the line in
/// force, the one the box is about. A line may be a place that holds none, or a note such as "3 lines not shown".
/// </summary>
internal sealed partial class FileLineViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpokenName))]
    public partial int Number { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsComment), nameof(SpokenName))]
    public partial string Text { get; set; } = string.Empty;

    /// <summary>
    /// The line in coloured runs, when the file is code that has colours; none for a plain line.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsColored))]
    public partial IReadOnlyList<CodeSegment> Segments { get; set; }

    public bool IsColored
    {
        get { return Segments != null; }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpokenName))]
    public partial bool IsCurrent { get; set; }

    public bool IsFinding { get; init; }

    public bool IsMoved { get; init; }

    public bool IsAdded { get; init; }

    public bool IsContinuation { get; init; }

    public bool ShowsPlus { get { return IsAdded && !IsContinuation; } }

    /// <summary>
    /// Whether the place holds a line: a rule near the start or the end of its file has fewer lines than places.
    /// </summary>
    [ObservableProperty]
    public partial bool IsPresent { get; set; }

    public bool IsHeaderOrGap
    {
        get { return !IsContinuation && (!HasNumber || Text.TrimStart().StartsWith('[')); }
    }

    public bool HasNumber
    {
        get
        {
            return Number > 0;
        }
    }

    public bool IsComment
    {
        get
        {
            var trimmed = Text.TrimStart();

            return trimmed.StartsWith('#') || trimmed.StartsWith(';');
        }
    }

    public string SpokenName
    {
        get
        {
            if(IsContinuation)
                return Text.TrimStart();

            if(IsAdded)
                return HasNumber ? $"Line {Number}, added: {Text}" : $"Added: {Text.TrimStart()}";

            var mark = string.Empty;

            if(IsCurrent)
            {
                mark = ". This line sets the rule.";
            }
            else if(IsFinding)
            {
                mark = ". The finding points to this line.";
            }
            else if(IsMoved)
            {
                mark = ". The hook line moves here.";
            }

            return $"Line {Number}: {Text}{mark}";
        }
    }

    /// <summary>
    /// Takes this line of the file, or leaves the place empty.
    /// </summary>
    public void Take(FileLine line, bool isCurrent)
    {
        IsPresent = line != null;
        Number = line != null ? line.Number : 0;
        Text = line != null && line.Text != null ? line.Text : string.Empty;
        IsCurrent = isCurrent;
    }
}