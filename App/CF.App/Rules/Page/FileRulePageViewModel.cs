using System;
using System.Collections.Generic;
using System.Linq;
using CF.App.Parts;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Rules;
using CF.Core.Texts;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CF.App.Rules.Page;

/// <summary>
/// The page of a rule that .editorconfig sets: what the rule is, where the file sets it, the lines of the file round that
/// one, and where Rules lists the rule for each setting the file can hold. It is read-only: nothing here changes the rule
/// or the file.
/// One page is bound to whichever file rule is chosen.
/// </summary>
internal sealed partial class FileRulePageViewModel : ObservableObject
{
    private static string FileName { get; } = ".editorconfig";

    private readonly Action<int> _openFile;

    public FileRulePageViewModel(Action<int> openFile)
    {
        _openFile = openFile;
        Settings = RowsFor(Strictness.Standard);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Id), nameof(Title), nameof(HasTitle), nameof(StateWord), nameof(StateSpokenName), nameof(StateToolTip), nameof(Note), nameof(HasNote), nameof(LineHeadText), nameof(LinesSpokenName))]
    public partial FileRule Rule { get; set; }

    /// <summary>
    /// The id, empty while no rule is bound.
    /// </summary>
    public string Id
    {
        get
        {
            if(Rule == null)
                return string.Empty;

            return TextOrEmpty.Of(Rule.Id);
        }
    }

    public string Title
    {
        get
        {
            if(Rule == null)
                return string.Empty;

            return TextOrEmpty.Of(Rule.Title);
        }
    }

    public bool HasTitle
    {
        get
        {
            return Rule != null && Rule.Title != null;
        }
    }

    /// <summary>
    /// The first word of the state: "On", "Off", or the command line's word for a state with no word of its own.
    /// </summary>
    public string StateWord
    {
        get
        {
            var main = MainPlace;

            if(main == null || main.Effect == null)
                return "Not set";

            return main.Effect;
        }
    }

    /// <summary>
    /// What is said under the title when CommitFence has no description of the ID, otherwise empty.
    /// </summary>
    public string Note
    {
        get
        {
            if(Rule == null)
                return string.Empty;

            return TextOrEmpty.Of(Rule.Note);
        }
    }

    public bool HasNote
    {
        get { return Rule != null && Rule.Note != null; }
    }

    public string StateSpokenName
    {
        get
        {
            return StateWord + StateSuffix;
        }
    }

    public EffectKind Kind
    {
        get
        {
            var main = MainPlace;

            if(main == null)
                return EffectKind.Unset;

            return PlaceKind(main);
        }
    }

    public static EffectKind PlaceKind(FileRulePlace place)
    {
        switch(place.Severity)
        {
            case Severity.Block:
                return EffectKind.Block;
            case Severity.Warn:
                return EffectKind.Warn;
            default:
                return EffectKind.Off;
        }
    }

    public bool IsBlock
    {
        get
        {
            return Kind == EffectKind.Block;
        }
    }

    public bool IsWarn
    {
        get
        {
            return Kind == EffectKind.Warn;
        }
    }

    public bool IsOff
    {
        get
        {
            return !IsBlock && !IsWarn;
        }
    }

    public string StateSuffix
    {
        get
        {
            var count = HasExceptions ? ", " + Rule.ExceptionCount : string.Empty;
            var language = Rule == null ? string.Empty : Rule.Language;

            return $" for all {language} files{count}" + (MainPlace == null ? " in the file" : ", set in the file");
        }
    }

    public string StateToolTip
    {
        get
        {
            if(MainPlace == null)
                return StateSpokenName;

            return $"{StateWord} for all {Rule.Language} files: {Rule.Setting}, on line {Rule.Line} of {FileName}.{ExceptionsSentence()} Change it in the file.";
        }
    }

    public string LineHeadText
    {
        get
        {
            if(!HasExceptions && Rule != null && Rule.Line.HasValue)
                return $"line {Rule.Line.Value} sets this rule";

            var count = Places.Count;
            var scope = MainPlace == null ? ", for some files only" : string.Empty;
            var order = count > 1 ? " A later line overrides an earlier one." : string.Empty;

            return $"{count} {(count == 1 ? "line sets" : "lines set")} this rule{scope}.{order}";
        }
    }

    public bool HasExceptions
    {
        get { return Rule != null && Rule.Exceptions.Count > 0; }
    }

    public FilePlaceViewModel FirstPlace
    {
        get { return Places.Count > 0 ? Places[0] : null; }
    }

    public string LinesSpokenName
    {
        get
        {
            var order = Places.Count > 1 ? " A later line overrides an earlier one." : string.Empty;

            return $"Lines of {FileName} that set this rule, {Places.Count} {(Places.Count == 1 ? "place" : "places")}.{order}";
        }
    }

    /// <summary>
    /// The places for the lines of the file round the rule's. They are made once.
    /// </summary>
    public IReadOnlyList<FileLineViewModel> Lines
    {
        get
        {
            return Places.Count > 0 ? Places[0].Lines : Array.Empty<FileLineViewModel>();
        }
    }

    public IReadOnlyList<FilePlaceViewModel> Places { get; private set; } = Array.Empty<FilePlaceViewModel>();

    /// <summary>
    /// The rows of the table, up to three: the file's words that mark the rule as block, those that mark it as warn and
    /// those that are off, as the strictness in force maps them.
    /// </summary>
    public IReadOnlyList<FileSettingRowViewModel> Settings { get; private set; }

    /// <summary>
    /// Binds the page to this rule: the same places and rows say what this rule's file says, and where Rules lists the rule
    /// for each word under the strictness in force.
    /// </summary>
    public void Show(FileRule rule, Strictness strictness)
    {
        Places = PlacesOf(rule);
        Rule = rule;
        Settings = RowsFor(strictness);

        foreach(var row in Settings)
        {
            row.IsCurrent = IsCurrent(rule, row);

            var patterns = ExceptionPatterns(rule, row.EffectWord);

            row.Tag = row.IsCurrent && rule.Exceptions.Count > 0 ? $"For all {rule.Language} files" : string.Empty;

            if(patterns.Count > 0)
                row.Tag += (row.IsCurrent ? ", and for " : "For ") + string.Join(", ", patterns);
        }

        OnPropertyChanged(string.Empty);
    }

    /// <summary>
    /// The place of the rule's main setting; nothing while no rule is bound or the file has no main setting for it.
    /// </summary>
    private FileRulePlace MainPlace
    {
        get
        {
            if(Rule == null)
                return null;

            return Rule.Main;
        }
    }

    private string ExceptionsSentence()
    {
        var lines = new List<string>();

        foreach(var place in Rule.Exceptions)
        {
            lines.Add(place.Line.ToString());
        }

        switch(lines.Count)
        {
            case 0:
                return string.Empty;
            case 1:
                return $" Line {lines[0]} sets it differently for some files.";
            default:
                return $" Lines {string.Join(", ", lines.SkipLast(1))} and {lines[lines.Count - 1]} set it differently for some files.";
        }
    }

    private List<FilePlaceViewModel> PlacesOf(FileRule rule)
    {
        var places = new List<FilePlaceViewModel>();

        foreach(var place in rule.Places)
        {
            places.Add(new FilePlaceViewModel(rule, place, _openFile));
        }

        return places;
    }

    private static List<string> ExceptionPatterns(FileRule rule, string effectWord)
    {
        var patterns = new List<string>();

        foreach(var place in rule.Exceptions)
        {
            if(place.Effect == effectWord)
                patterns.Add(place.Pattern);
        }

        return patterns;
    }

    private static bool IsCurrent(FileRule rule, FileSettingRowViewModel row)
    {
        if(rule.Main == null)
            return false;

        foreach(var piece in TextPieces.PiecesOf(row.Words, ','))
        {
            // the words of the file are compared without regard to case, as the .editorconfig does
            if(string.Equals(piece.TrimStart(), rule.Setting, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static List<FileSettingRowViewModel> RowsFor(Strictness strictness)
    {
        var words = new string[] { "error", "warning", "suggestion" };
        var rows = new List<FileSettingRowViewModel>();
        var off = WordsWithEffect(words, strictness, null);

        off.Add("silent");
        off.Add("none");

        AddRow(rows, new SettingRowRequest { Words = WordsWithEffect(words, strictness, Severity.Block), Kind = EffectKind.Block, EffectWord = "Blocks", Push = "Listed under Blocks on Rules." });
        AddRow(rows, new SettingRowRequest { Words = WordsWithEffect(words, strictness, Severity.Warn), Kind = EffectKind.Warn, EffectWord = "Warns", Push = "Listed under Warns on Rules." });
        AddRow(rows, new SettingRowRequest { Words = off, Kind = EffectKind.Off, EffectWord = "Off", Push = "Listed under Off on Rules." });

        return rows;
    }

    private static List<string> WordsWithEffect(string[] words, Strictness strictness, Severity? effect)
    {
        var found = new List<string>();

        foreach(var word in words)
        {
            if(strictness.EffectOf(word) == effect)
                found.Add(word);
        }

        return found;
    }

    private static void AddRow(List<FileSettingRowViewModel> rows, SettingRowRequest request)
    {
        var joined = string.Join(", ", request.Words);

        if(joined.Length > 0)
            rows.Add(new FileSettingRowViewModel(joined, request.Kind, request.EffectWord, request.Push));
    }
}