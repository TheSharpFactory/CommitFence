using System;
using System.Collections.Generic;
using CF.App.Parts;
using CF.Core.Code;
using CF.Core.Collections;
using CF.Core.Findings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Rules;

/// <summary>
/// The row of a rule that .editorconfig sets: its id, its title, what the file's setting does to a push as a fact, and the
/// line of the file that sets it. It holds no control that changes the rule: the product does not change that file.
/// </summary>
internal sealed partial class FileRuleRowViewModel : RuleListItemViewModel
{
    private static string FileName { get; } = ".editorconfig";

    private readonly Action<int> _openFile;
    private FileRulePlace _displayed;
    private List<FileRowPlace> _places = new List<FileRowPlace>();
    private int _placeFocus = -1;

    public FileRuleRowViewModel(FileRule rule, Action<int> openFile)
    {
        _openFile = openFile;
        Rule = rule;
        Id = rule.Id;

        var letters = LettersIn(rule.Id);

        IdFamily = rule.Id.AsSpan(0, letters).ToString();
        IdNumber = rule.Id.AsSpan(letters).ToString();
        Update(rule);
    }

    public event Action OpenPageRequested;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RingOnRow), nameof(RingOnLine), nameof(RingOnMorePlaces))]
    public partial RowPart Part { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RingOnRow), nameof(RingOnLine), nameof(RingOnMorePlaces))]
    public partial bool IsRingVisible { get; set; }

    public IReadOnlyList<FileEffectScope> OtherEffects { get; private set; } = Array.Empty<FileEffectScope>();

    public bool IsScopedOnly
    {
        get
        {
            return OtherEffects.Count > 0;
        }
    }

    public bool HasDetails
    {
        get
        {
            return IsScopedOnly || HasPlaces;
        }
    }

    public bool Varies { get; private set; }

    public bool HasPlaces
    {
        get
        {
            return _places.Count > 1;
        }
    }

    public string ElsewhereText
    {
        get
        {
            if(HasPlaces && !Varies && Rule.Main == null)
                return "not set elsewhere";

            return null;
        }
    }

    public IReadOnlyList<FileRowPlace> VisiblePlaces { get; private set; } = Array.Empty<FileRowPlace>();

    public int HiddenPlaces
    {
        get
        {
            return _places.Count - VisiblePlaces.Count;
        }
    }

    public bool ShowsMorePlaces
    {
        get
        {
            return HiddenPlaces > 0;
        }
    }

    public string MorePlacesText
    {
        get
        {
            return $"{HiddenPlaces} more places";
        }
    }

    public string MorePlacesName
    {
        get
        {
            return $"{MorePlacesText} of {Id}, open the rule";
        }
    }

    public bool RingOnMorePlaces
    {
        get
        {
            return IsRingVisible && _placeFocus == VisiblePlaces.Count;
        }
    }

    /// <summary>
    /// The rule as the body listed it.
    /// </summary>
    public FileRule Rule { get; private set; }

    public string Id { get; }

    public string IdFamily { get; }

    public string IdNumber { get; }

    public bool IsUnset
    {
        get
        {
            return !Varies && _displayed == null;
        }
    }

    public string UnsetTip
    {
        get
        {
            return $"Not set for all {Rule.Language} files in {FileName}, so the rule's own default holds for them. Change it in the file.";
        }
    }

    public string Title
    {
        get
        {
            if(Rule.Title == null)
                return string.Empty;

            return Rule.Title;
        }
    }

    /// <summary>
    /// The rule is on in the file: the mark and the word of its effect are drawn.
    /// </summary>
    public bool ShowsEffect
    {
        get
        {
            return Varies || DisplayedState() == FileRuleState.On;
        }
    }

    /// <summary>
    /// The file switches the rule off: "Off in the file" stands across the effect's place and the line's.
    /// </summary>
    public bool IsOffInFile
    {
        get
        {
            return !Varies && DisplayedState() == FileRuleState.Off;
        }
    }

    /// <summary>
    /// The file's setting says nothing the product can state as an effect (its own default, or a word the build does not
    /// understand): the command line's word stands in the effect's place.
    /// </summary>
    public bool ShowsStateWord
    {
        get
        {
            if(Varies || IsUnset)
                return false;

            var state = DisplayedState();

            return state == FileRuleState.OwnDefault || state == FileRuleState.NotUnderstood;
        }
    }

    public bool MarkIsBlock
    {
        get
        {
            return ShowsEffect && !Varies && EffectKind == EffectKind.Block;
        }
    }

    public bool MarkIsWarn
    {
        get
        {
            return ShowsEffect && !Varies && EffectKind == EffectKind.Warn;
        }
    }

    public bool MarkIsOff
    {
        get
        {
            return ShowsEffect && !Varies && EffectKind == EffectKind.Off;
        }
    }

    public EffectKind EffectKind
    {
        get
        {
            if(DisplayedBlocks())
                return EffectKind.Block;

            return EffectKind.Warn;
        }
    }

    public string EffectWord
    {
        get
        {
            if(Varies)
                return "Varies";

            if(DisplayedBlocks())
                return "Blocks";

            return "Warns";
        }
    }

    /// <summary>
    /// The command line's word for a state with no sentence of its own: "default", "not understood".
    /// </summary>
    public string StateWord
    {
        get
        {
            if(_displayed == null || _displayed.Effect == null)
                return string.Empty;

            return _displayed.Effect;
        }
    }

    /// <summary>
    /// The title is weight 400 in ink-2 for a rule the file switches off.
    /// </summary>
    public bool RuleIsOff
    {
        get
        {
            return IsOffInFile;
        }
    }

    /// <summary>
    /// The setting shown in the row has a link to its line in the file.
    /// </summary>
    public bool ShowsLine
    {
        get
        {
            return !HasPlaces && Line.HasValue;
        }
    }

    public string LineText
    {
        get
        {
            return $"line {Line}";
        }
    }

    public string LineSection
    {
        get
        {
            return $"[{DisplayedPattern()}]";
        }
    }

    public string LineTipEnd
    {
        get
        {
            return $" sets it to {DisplayedSetting()}. Opens the file at this line.";
        }
    }

    public string LineSpokenName
    {
        get
        {
            return $"Set on line {Line} of {FileName}. Open the file there.";
        }
    }

    /// <summary>
    /// What a row says when it is shown to the pointer: the whole title, and for a rule the file switches off, how.
    /// </summary>
    public string OffToolTip
    {
        get
        {
            if(_displayed == null)
                return string.Empty;

            if(_displayed.IsOffByStrictness)
                return $"Off under the current strictness. {FileName} sets it to {_displayed.Setting} on line {Line}.";

            return $"Off for {Rule.Scope(_displayed)}: {_displayed.Setting}, on line {Line} of {FileName}. Change it in the file.";
        }
    }

    public string StateToolTip
    {
        get
        {
            if(DisplayedState() == FileRuleState.OwnDefault)
                return $"{FileName} sets this rule to default, on line {Line}: the rule's own default applies, and what it does to a push is not known here.";

            return $"{FileName} sets this rule to '{DisplayedSetting()}', on line {Line}, and the build does not understand that word, so it has no effect the product can state.";
        }
    }

    public bool RingOnRow
    {
        get
        {
            return IsRingVisible && Part == RowPart.Row;
        }
    }

    public bool RingOnLine
    {
        get
        {
            return !HasPlaces && IsRingVisible && Part == RowPart.Line;
        }
    }

    public string SpokenName
    {
        get
        {
            if(Rule.Note == null)
                return SpokenNameOfSettings;

            return $"{SpokenNameOfSettings} {Rule.Note}";
        }
    }

    private int? Line
    {
        get
        {
            if(_displayed == null)
                return null;

            return _displayed.Line;
        }
    }

    /// <summary>
    /// What a screen reader says for the whole row.
    /// </summary>
    private string MainSpokenName
    {
        get
        {
            var title = string.Empty;

            if(Rule.Title != null)
                title = $", {Rule.Title}";

            if(IsUnset)
                return $"{Id}{title}. From {FileName}, on and off set in the file. Not set for all {Rule.Language} files.";

            if(_displayed != null && _displayed.IsOffByStrictness)
                return $"{Id}{title}. From {FileName}. Off under the current strictness.";

            if(IsOffInFile)
                return $"{Id}{title}. From {FileName}, on and off set in the file. Off in the file.";

            if(ShowsStateWord)
                return $"{Id}{title}. From {FileName}, on and off set in the file. {StateWord}. Set on line {Line} of {FileName}.";

            var effect = "Only warns";

            if(DisplayedBlocks())
                effect = "Blocks a push";

            return $"{Id}{title}. From {FileName}, on and off set in the file. On. {effect}. Set on line {Line} of {FileName}.";
        }
    }

    private string SpokenNameOfSettings
    {
        get
        {
            if(HasPlaces)
                return SpokenNameOfPlaces();

            if(IsScopedOnly)
                return $"{Id}, {Title}. {OtherEffects[0].Spoken}. Set at line {Line}.";

            if(Rule.Exceptions.Count == 0)
                return MainSpokenName;

            var summary = new List<string>();

            foreach(var line in Rule.ExceptionLines())
            {
                summary.Add(line.Replace("Blocks for ", "it blocks a push for ", StringComparison.Ordinal)
                    .Replace("Warns for ", "it only warns for ", StringComparison.Ordinal).Replace("Off for ", "it is off for ", StringComparison.Ordinal));
            }

            var count = Rule.Exceptions.Count;
            var how = "differently";
            var noun = "patterns";

            if(IsUnset)
                how = "only";

            if(count == 1)
                noun = "pattern";

            return $"{MainSpokenName} Set {how} for {count} {noun}: {string.Join("; ", summary)}.";
        }
    }

    /// <summary>
    /// Takes in what the file says now, keeping this row as the object the list holds.
    /// </summary>
    public void Update(FileRule rule)
    {
        Rule = rule;
        _displayed = rule.ListedPlace;

        var places = new List<FileRulePlace>(rule.Places);

        Varies = PlacesDiffer(places);
        _places = RowPlacesOf(places, rule.Main);
        VisiblePlaces = PlacesToShow();
        OtherEffects = Array.Empty<FileEffectScope>();

        if(rule.Main == null && places.Count == 1)
            OtherEffects = new FileEffectScope[] { DescribeScope(places[0]) };

        ResetPart();
        OnPropertyChanged(string.Empty);
    }

    public void ApplyFilter(RuleFilter filter)
    {
        foreach(var place in _places)
        {
            place.ApplyFilter(filter);
        }

        OnPropertyChanged(nameof(SpokenName));
    }

    public static bool MatchesEffect(FileRulePlace place, RuleFilter filter)
    {
        switch(filter)
        {
            case RuleFilter.Blocks:
                return place.State == FileRuleState.On && place.Severity == Severity.Block;
            case RuleFilter.Warns:
                return place.State == FileRuleState.On && place.Severity == Severity.Warn;
            case RuleFilter.Off:
                return place.State == FileRuleState.Off;
            case RuleFilter.All:
                return false;
            default:
                throw new ArgumentOutOfRangeException(nameof(filter));
        }
    }

    public void MoveRight()
    {
        if(HasPlaces)
        {
            var last = VisiblePlaces.Count - 1;

            if(ShowsMorePlaces)
                last = VisiblePlaces.Count;

            FocusPlace(Math.Min(_placeFocus + 1, last));
        }
        else if(ShowsLine)
        {
            Part = RowPart.Line;
        }
    }

    public void MoveLeft()
    {
        if(HasPlaces)
        {
            FocusPlace(Math.Max(-1, _placeFocus - 1));
        }
        else
        {
            Part = RowPart.Row;
        }
    }

    public void ResetPart()
    {
        FocusPlace(-1);
    }

    partial void OnIsRingVisibleChanged(bool value)
    {
        UpdatePlaceRings();
    }

    private static int LettersIn(string id)
    {
        var letters = 0;

        while(letters < id.Length && char.IsLetter(id[letters]))
        {
            letters++;
        }

        return letters;
    }

    private static FileEffectScope DescribeScope(FileRulePlace place)
    {
        return new FileEffectScope
        {
            Kind = Page.FileRulePageViewModel.PlaceKind(place),
            Text = "Only in ",
            Pattern = place.Pattern,
            Spoken = $"{place.Effect} only in {place.Pattern}; not set elsewhere",
            Suffix = ", not set elsewhere"
        };
    }

    /// <summary>
    /// Whether the places of a rule do not all do the same.
    /// </summary>
    private static bool PlacesDiffer(List<FileRulePlace> places)
    {
        for(var i = 1; i < places.Count; i++)
        {
            if(places[i].Effect != places[0].Effect)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The places a row lists when the rule is set in more than one: the place that sets it everywhere else last.
    /// </summary>
    private List<FileRowPlace> RowPlacesOf(List<FileRulePlace> places, FileRulePlace main)
    {
        var rows = new List<FileRowPlace>();

        if(places.Count <= 1)
            return rows;

        StableSort.Sort(places, new FilePlaceOrder(main).Compare);

        foreach(var place in places)
        {
            rows.Add(new FileRowPlace(place, place == main, _openFile));
        }

        return rows;
    }

    /// <summary>
    /// All of the places of a rule when there are four or fewer, else the first two and the one that sets it everywhere else.
    /// </summary>
    private List<FileRowPlace> PlacesToShow()
    {
        if(_places.Count <= 4)
            return _places;

        var shown = new List<FileRowPlace> { _places[0], _places[1] };

        foreach(var place in _places)
        {
            if(place.IsEverywhereElse)
                shown.Add(place);
        }

        return shown;
    }

    private FileRuleState? DisplayedState()
    {
        if(_displayed == null)
            return null;

        return _displayed.State;
    }

    private bool DisplayedBlocks()
    {
        return _displayed != null && _displayed.Severity == Severity.Block;
    }

    private string DisplayedPattern()
    {
        if(_displayed == null)
            return null;

        return _displayed.Pattern;
    }

    private string DisplayedSetting()
    {
        if(_displayed == null)
            return null;

        return _displayed.Setting;
    }

    private string SpokenNameOfPlaces()
    {
        var label = Id;

        if(Rule.Title != null)
            label = $"{Id}, {Rule.Title}";

        var matching = new List<string>();
        var others = new List<string>();

        foreach(var place in _places)
        {
            if(place.IsDimmed)
            {
                others.Add(place.SpokenName);
            }
            else
            {
                matching.Add(place.SpokenName);
            }
        }

        var effect = EffectWord;

        if(IsOffInFile)
        {
            effect = "Off";
        }
        else if(ShowsStateWord)
        {
            effect = StateWord;
        }

        var spoken = $"{label}. {effect}. {string.Join("; ", matching)}.";

        if(others.Count > 0)
            spoken += $" Also: {string.Join("; ", others)}.";

        if(ElsewhereText != null)
            spoken += $" {ElsewhereText}.";

        return spoken;
    }

    private void FocusPlace(int index)
    {
        _placeFocus = index;
        Part = RowPart.Line;

        if(index < 0)
            Part = RowPart.Row;

        UpdatePlaceRings();
    }

    private void UpdatePlaceRings()
    {
        for(var i = 0; i < VisiblePlaces.Count; i++)
        {
            VisiblePlaces[i].IsFocused = IsRingVisible && _placeFocus == i;
        }

        OnPropertyChanged(nameof(RingOnMorePlaces));
    }

    [RelayCommand]
    private void OpenFile()
    {
        if(HasPlaces && _placeFocus == VisiblePlaces.Count)
        {
            OpenPage();
        }
        else if(HasPlaces && _placeFocus >= 0)
        {
            VisiblePlaces[_placeFocus].OpenCommand.Execute(null);
        }
        else if(Line.HasValue)
        {
            _openFile(Line.Value);
        }
    }

    [RelayCommand]
    private void OpenPage()
    {
        if(OpenPageRequested != null)
            OpenPageRequested();
    }
}