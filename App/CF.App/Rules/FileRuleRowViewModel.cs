using CF.App.Parts;
using CF.Core.Code;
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
    private const string _fileName = ".editorconfig";

    private readonly Action<int> _openFile;
    private RuleFilter _filter;
    private FileRulePlace? _displayed;

    public IReadOnlyList<FileEffectScope> OtherEffects { get; private set; } = [];
    public bool HasMixedEffects { get { return OtherEffects.Count > 0; } }
    public bool IsScopedOnly { get { return Rule.Main == null && HasMixedEffects && OtherEffects.Count == 1; } }
    public EffectKind OtherEffectKind { get { return HasMixedEffects ? OtherEffects[0].Kind : EffectKind.Unset; } }
    public bool OtherIsBlock { get { return OtherEffectKind == EffectKind.Block; } }
    public bool OtherIsWarn { get { return OtherEffectKind == EffectKind.Warn; } }
    public bool OtherIsOff { get { return OtherEffectKind == EffectKind.Off; } }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RingOnRow), nameof(RingOnLine))]
    public partial RowPart Part { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RingOnRow), nameof(RingOnLine))]
    public partial bool IsRingVisible { get; set; }

    public FileRuleRowViewModel(FileRule rule, Action<int> openFile)
    {
        _openFile = openFile;
        Rule = rule;
        Id = rule.Id;
        (IdFamily, IdNumber) = SplitId(rule.Id);
        ShowUnder(RuleFilter.All);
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
            return _displayed == null;
        }
    }

    public string UnsetTip
    {
        get
        {
            return $"Not set for all {Rule.Language} files in {_fileName}, so the rule's own default holds for them. Change it in the file.";
        }
    }

    public string Title
    {
        get
        {
            return Rule.Title ?? string.Empty;
        }
    }

    /// <summary>
    /// The rule is on in the file: the mark and the word of its effect are drawn.
    /// </summary>
    public bool ShowsEffect
    {
        get
        {
            return _displayed?.State == FileRuleState.On;
        }
    }

    /// <summary>
    /// The file switches the rule off: "Off in the file" stands across the effect's place and the line's.
    /// </summary>
    public bool IsOffInFile
    {
        get
        {
            return _displayed?.State == FileRuleState.Off;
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
            return !IsUnset && _displayed?.State is FileRuleState.OwnDefault or FileRuleState.NotUnderstood;
        }
    }

    public bool MarkIsBlock
    {
        get
        {
            return ShowsEffect && _displayed?.Severity == Severity.Block;
        }
    }

    public bool MarkIsWarn
    {
        get
        {
            return ShowsEffect && _displayed?.Severity == Severity.Warn;
        }
    }

    public EffectKind EffectKind
    {
        get
        {
            return _displayed?.Severity == Severity.Block ? EffectKind.Block : EffectKind.Warn;
        }
    }

    public string EffectWord
    {
        get
        {
            return _displayed?.Severity == Severity.Block ? "Blocks" : "Warns";
        }
    }

    /// <summary>
    /// The command line's word for a state with no sentence of its own: "default", "not understood".
    /// </summary>
    public string StateWord
    {
        get
        {
            return _displayed?.Effect ?? string.Empty;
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
            return Line != null;
        }
    }

    private int? Line
    {
        get { return _displayed?.Line; }
    }

    public string LineText
    {
        get
        {
            return $"line {Line}";
        }
    }

    public string LineToolTip
    {
        get
        {
            return $"Line {Line} of {_fileName} sets this rule. Open the file there.";
        }
    }

    public string LineSpokenName
    {
        get
        {
            return $"Set on line {Line} of {_fileName}. Open the file there.";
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
                return $"Off under the current strictness. {_fileName} sets it to {_displayed.Setting} on line {Line}.";

            return $"Off for {Rule.Scope(_displayed)}: {_displayed.Setting}, on line {Line} of {_fileName}. Change it in the file.";
        }
    }

    public string StateToolTip
    {
        get
        {
            return _displayed?.State == FileRuleState.OwnDefault
                ? $"{_fileName} sets this rule to default, on line {Line}: the rule's own default applies, and what it does to a push is not known here."
                : $"{_fileName} sets this rule to '{_displayed?.Setting}', on line {Line}, and the build does not understand that word, so it has no effect the product can state.";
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
            return IsRingVisible && Part == RowPart.Line;
        }
    }

    /// <summary>
    /// What a screen reader says for the whole row.
    /// </summary>
    private string MainSpokenName
    {
        get
        {
            var title = Rule.Title == null ? string.Empty : $", {Rule.Title}";
            if(IsUnset)
                return $"{Id}{title}. From {_fileName}, on and off set in the file. Not set for all {Rule.Language} files.";

            if(_displayed?.IsOffByStrictness == true)
                return $"{Id}{title}. From {_fileName}. Off under the current strictness.";

            if(IsOffInFile)
                return $"{Id}{title}. From {_fileName}, on and off set in the file. Off in the file.";

            if(ShowsStateWord)
                return $"{Id}{title}. From {_fileName}, on and off set in the file. {StateWord}. Set on line {Line} of {_fileName}.";

            return $"{Id}{title}. From {_fileName}, on and off set in the file. On. {(_displayed?.Severity == Severity.Block ? "Blocks a push" : "Only warns")}. Set on line {Line} of {_fileName}.";
        }
    }

    public string SpokenName
    {
        get
        {
            return Rule.Note == null ? SpokenNameOfSettings : $"{SpokenNameOfSettings} {Rule.Note}";
        }
    }

    private string SpokenNameOfSettings
    {
        get
        {
            if(HasMixedEffects && _displayed != null)
            {
                var label = Rule.Title == null ? Id : $"{Id}, {Rule.Title}";
                if(Rule.Main == null)
                    return $"{label}. {string.Join("; ", OtherEffects.Select(effect => effect.Spoken))}. Set at line {_displayed.Line}.";

                var primary = _displayed == Rule.Main ? _displayed.Effect : Describe(_displayed.Effect, Rule.Places.Where(place => place.Effect == _displayed.Effect).ToList()).Spoken;
                var other = string.Join("; ", OtherEffects.Select(effect => char.ToLowerInvariant(effect.Spoken[0]) + effect.Spoken[1..]));
                return $"{label}. {primary}; {other}. Set at line {Line}.";
            }

            if(Rule.Exceptions.Count == 0)
                return MainSpokenName;

            var summary = Rule.ExceptionLines().Select(line => line.Replace("Blocks for ", "it blocks a push for ", StringComparison.Ordinal)
                .Replace("Warns for ", "it only warns for ", StringComparison.Ordinal).Replace("Off for ", "it is off for ", StringComparison.Ordinal));
            var count = Rule.Exceptions.Count;
            return $"{MainSpokenName} Set {(IsUnset ? "only" : "differently")} for {count} {(count == 1 ? "pattern" : "patterns")}: {string.Join("; ", summary)}.";
        }
    }

    /// <summary>
    /// Takes in what the file says now, keeping this row as the object the list holds.
    /// </summary>
    public void Update(FileRule rule)
    {
        Rule = rule;
        ShowUnder(_filter);
    }

    public void ShowUnder(RuleFilter filter)
    {
        _filter = filter;
        _displayed = filter == RuleFilter.All ? Rule.ListedPlace : Rule.Places.FirstOrDefault(place => MatchesEffect(place, filter)) ?? Rule.ListedPlace;
        OtherEffects = Rule.Places.GroupBy(place => place.Effect)
            .Where(group => Rule.Main == null || group.Key != _displayed?.Effect)
            .OrderBy(group => group.Key != _displayed?.Effect)
            .ThenBy(group => group.Key switch { "Blocks" => 0, "Warns" => 1, "Off" => 2, _ => 3 })
            .Select(group => Describe(group.Key, group.ToList())).ToList();
        OnPropertyChanged(string.Empty);
    }

    public static bool MatchesEffect(FileRulePlace place, RuleFilter filter)
    {
        return filter switch
        {
            RuleFilter.Blocks => place is { State: FileRuleState.On, Severity: Severity.Block },
            RuleFilter.Warns => place is { State: FileRuleState.On, Severity: Severity.Warn },
            RuleFilter.Off => place.State == FileRuleState.Off,
            RuleFilter.All => false,
            _ => throw new ArgumentOutOfRangeException(nameof(filter))
        };
    }

    private FileEffectScope Describe(string effect, List<FileRulePlace> places)
    {
        var kind = Page.FileRulePageViewModel.PlaceKind(places[0]);
        if(Rule.Main is { } main && places.Contains(main))
        {
            var exclusions = Rule.Exceptions.Where(place => place.Effect != effect).Select(place => place.Pattern).Distinct().ToList();
            if(exclusions.Count == 1)
                return new FileEffectScope(kind, effect + " outside ", exclusions[0], effect + " everywhere else");

            return new FileEffectScope(kind, effect + " everywhere else", null, effect + " everywhere else");
        }

        var patterns = places.Select(place => place.Pattern).Distinct().ToList();
        if(Rule.Main == null && Rule.Places.All(place => place.Effect == effect))
        {
            const string suffix = ", not set elsewhere";
            if(patterns.Count == 1)
                return new FileEffectScope(kind, "Only in ", patterns[0], $"{effect} only in {patterns[0]}; not set elsewhere", suffix);

            return new FileEffectScope(kind, $"Only in {patterns.Count} places{suffix}", null, $"{effect} only in {patterns.Count} places; not set elsewhere");
        }

        if(patterns.Count == 1)
            return new FileEffectScope(kind, effect + " in ", patterns[0], effect + " in " + patterns[0]);

        var summary = $"{effect} in {patterns.Count} places";
        return new FileEffectScope(kind, summary, null, summary);
    }

    public void MoveRight()
    {
        if(ShowsLine)
            Part = RowPart.Line;
    }

    public void MoveLeft()
    {
        Part = RowPart.Row;
    }

    [RelayCommand]
    private void OpenFile()
    {
        if(Line is int line)
            _openFile(line);
    }

    private static (string Family, string Number) SplitId(string id)
    {
        var letters = id.TakeWhile(char.IsLetter).Count();
        return (id.Substring(0, letters), id.Substring(letters));
    }
}
internal sealed record FileEffectScope(EffectKind Kind, string Text, string? Pattern, string Spoken, string Suffix = "");
