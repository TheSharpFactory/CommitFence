using System;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Review;

/// <summary>
/// One reason an incomplete review could not finish, in the form of a finding: what failed in the app's own words, what it is
/// about in the code font, and, under a header that opens, the tool's own message. The body's string is "about: what failed:
/// the tool's message"; a string with no second colon has no message and its header is not a button.
/// </summary>
internal sealed partial class ReasonViewModel : ObservableObject
{
    private static int LongestPathParts { get; } = 3;
    private static string MachineNotReady { get; } = "The machine is not ready";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpokenName))]
    public partial bool IsOpen { get; set; }

    private readonly Action _openDoctor;

    public ReasonViewModel(ReasonParts parts)
    {
        _openDoctor = parts.OpenDoctor;
        About = parts.About;
        Failed = parts.Failed;
        Message = parts.Message == null ? string.Empty : parts.Message;
        IsOpen = parts.StartsOpen && HasMessage;
    }

    public string About { get; }

    /// <summary>
    /// The machine is not ready: the opened part offers "Open Doctor".
    /// </summary>
    public bool OpensDoctor
    {
        get { return _openDoctor != null && HasMessage; }
    }

    public string Failed { get; }

    public string Message { get; }

    public bool HasMessage
    {
        get
        {
            return Message.Length > 0;
        }
    }

    public bool HasNoMessage
    {
        get
        {
            return Message.Length == 0;
        }
    }

    public string SpokenName
    {
        get
        {
            var state = HasMessage ? (IsOpen ? ", expanded" : ", folded") : string.Empty;

            return $"{Failed}, {About}{state}";
        }
    }

    /// <summary>
    /// Cuts the body's string into its three parts. What it is about is the part before the first colon and space; of the rest,
    /// the part up to its first colon and space is what failed (its first letter raised) and the part after is the message.
    /// </summary>
    public static ReasonViewModel Parse(string about, string reason, bool startsOpen, Action openDoctor = null)
    {
        var text = reason.AsSpan();
        var split = text.IndexOf(": ", StringComparison.Ordinal);
        var failed = split < 0 ? reason : text.Slice(0, split).ToString();
        var message = split < 0 ? ReadOnlySpan<char>.Empty : text.Slice(split + 2).Trim();

        return new ReasonViewModel(new ReasonParts
        {
            About = CutPaths(about),
            Failed = Raise(CutPaths(failed)),
            Message = message.IsEmpty ? null : CutPaths(message.ToString()),
            StartsOpen = startsOpen,
            OpenDoctor = reason.StartsWith(MachineNotReady, StringComparison.Ordinal) ? openDoctor : null
        });
    }

    /// <summary>
    /// A path with a drive letter or a leading slash and more than three parts is an ellipsis and its last two parts. The words
    /// around a path are never cut. The app is not told where the review's private copy is, so a path inside it is cut the same way.
    /// </summary>
    public static string CutPaths(string text)
    {
        return PathPattern().Replace(text, CutMatchedPath);
    }

    private static readonly char[] _pathSeparators = { '\\', '/' };

    private static string CutMatchedPath(Match match)
    {
        var path = match.Value;
        var text = path.AsSpan();
        var separator = text.Contains('\\') ? '\\' : '/';
        var previous = ReadOnlySpan<char>.Empty;
        var last = ReadOnlySpan<char>.Empty;
        var parts = 0;

        foreach(var range in text.SplitAny(_pathSeparators.AsSpan()))
        {
            var piece = text.Slice(range.Start.Value, range.End.Value - range.Start.Value);

            if(piece.IsEmpty)
                continue;

            previous = last;
            last = piece;
            parts++;
        }

        return parts <= LongestPathParts ? path : $"...{separator}{previous}{separator}{last}";
    }

    private static string Raise(string text)
    {
        return text.Length == 0 ? text : $"{char.ToUpperInvariant(text[0])}{text.AsSpan(1)}";
    }

    [GeneratedRegex(@"(?:(?<![A-Za-z0-9])[A-Za-z]:\\|(?<![A-Za-z0-9.\)])/)(?:[^\\/\s'""<>|:()]+[\\/])+[^\\/\s'""<>|:()]*")]
    private static partial Regex PathPattern();

    [RelayCommand]
    private void OpenDoctor()
    {
        if(_openDoctor != null)
            _openDoctor();
    }

    [RelayCommand]
    private void Toggle()
    {
        if(HasMessage)
            IsOpen = !IsOpen;
    }
}