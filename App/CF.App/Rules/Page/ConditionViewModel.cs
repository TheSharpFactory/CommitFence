using System.Globalization;
using CF.Core.Code;
using CF.Core.Rules;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Rules.Page;

/// <summary>
/// One condition of the sentence: a property, how it is compared and the value or values. It is edited here and written
/// with the rule when the person saves. What its pickers offer comes from the catalog through the page.
/// </summary>
internal sealed partial class ConditionViewModel : ObservableObject
{
    private const string _quickGroup = "Read from the file: runs in quick mode";
    private const string _buildGroup = "Needs the build: full review only";

    private readonly RulePageViewModel _page;

    [ObservableProperty]
    public partial string? PropertyName { get; set; }

    public bool IsOneOf
    {
        get { return Comparison == Comparison.IsOneOf; }
    }

    public Comparison Comparison { get; private set; }

    public bool IsList { get; private set; }

    public bool CanEditComparison
    {
        get { return PropertyName != null; }
    }

    /// <summary>
    /// A requirement that was just added and has no property yet: dismissing its first picker takes it away again.
    /// </summary>
    public bool IsJustAdded { get; set; }

    [ObservableProperty]
    public partial bool IsConflicted { get; set; }

    /// <summary>
    /// Whether the token is drawn with the edge of an invalid one: its property is missing, or it cannot hold with another.
    /// </summary>
    public bool ShowsInvalid
    {
        get { return IsInvalid || IsConflicted; }
    }

    /// <summary>
    /// A pattern is typed code, so the value is drawn in the code style.
    /// </summary>
    public bool ValueIsCode
    {
        get { return Comparison == Comparison.Matches || ValuesAreTypedNames; }
    }

    /// <summary>
    /// Names a person types (not words the property offers, and not numbers) are code, so they are drawn in the code face.
    /// </summary>
    private bool ValuesAreTypedNames
    {
        get { return Descriptor is { ValueType: PropertyValueType.Text, AllowedValues.Count: 0 } && Values.Count > 0; }
    }

    public bool ValueIsNotCode
    {
        get { return !ValueIsCode; }
    }

    public string CodeValueText
    {
        get { return ValueIsCode ? ValueText : string.Empty; }
    }

    public string PlainValueText
    {
        get { return ValueIsCode ? string.Empty : ValueText; }
    }

    [ObservableProperty]
    public partial IReadOnlyList<string> Values { get; set; } = new List<string>();

    [ObservableProperty]
    public partial bool CanRemove { get; set; }

    [ObservableProperty]
    public partial bool ShowsAnd { get; set; }

    [ObservableProperty]
    public partial bool IsWhereClause { get; set; }

    public ConditionViewModel(RulePageViewModel page, ClauseKind clause, string? propertyName, Comparison comparison, IReadOnlyList<string> values, bool isList = false)
    {
        _page = page;
        Clause = clause;
        PropertyName = propertyName;
        Comparison = comparison;
        IsList = isList || IsOneOf;
        Values = values;
        IsWhereClause = clause == ClauseKind.Where;
        PropertyPicker = new PickerViewModel("Property", 340, "Find a property", "No property matches.");
        PropertyPicker.Chosen += OnPropertyChosen;
        PropertyPicker.Dismissed += OnPropertyDismissed;
        ComparisonPicker = new ComparisonPickerViewModel(this);
    }

    public ClauseKind Clause { get; }

    public PickerViewModel PropertyPicker { get; }

    public ComparisonPickerViewModel ComparisonPicker { get; }

    public PropertyDescriptor? Descriptor
    {
        get
        {
            return _page.FindProperty(PropertyName);
        }
    }

    public bool IsEmpty
    {
        get
        {
            return PropertyName == null;
        }
    }

    public bool IsNotEmpty
    {
        get
        {
            return PropertyName != null;
        }
    }

    /// <summary>
    /// The property is not one of the artifact type: the language has no such property.
    /// </summary>
    public bool IsInvalid
    {
        get
        {
            return PropertyName != null && Descriptor == null;
        }
    }

    /// <summary>
    /// Whether this condition holds everything a rule needs of it: a property and a value that fits it.
    /// </summary>
    public bool IsComplete
    {
        get
        {
            return PropertyName != null && Values.Count > 0 && Values.All(value => (!CanEditComparison || value.Length > 0) && FitsKind(value));
        }
    }

    public string PropertyWords
    {
        get
        {
            return SentenceWords.Property(PropertyName);
        }
    }

    public string ComparisonWord
    {
        get
        {
            return RuleSentence.ComparisonWords(Comparison, IsList);
        }
    }

    public string ValueText
    {
        get
        {
            return SentenceWords.Value(Values);
        }
    }

    public string RemoveTip
    {
        get { return IsWhereClause ? "Remove this condition" : "Remove this requirement"; }
    }

    /// <summary>
    /// What this condition says of its property when it is named beside others on the same property: "at least 50", "not 40".
    /// </summary>
    public string ConflictPart
    {
        get
        {
            var values = SentenceWords.Value(Values);
            return Comparison switch
            {
                Comparison.AtMost => $"at most {values}",
                Comparison.AtLeast => $"at least {values}",
                Comparison.IsNot => IsList ? $"none of {values}" : $"not {values}",
                Comparison.IsOneOf => $"one of {values}",
                Comparison.Matches => $"matching {values}",
                Comparison.Is => $"equal to {values}",
                _ => $"equal to {values}"
            };
        }
    }

    public string PropertyTip
    {
        get
        {
            return $"Property of {_page.ArtifactWords}";
        }
    }

    public string PropertySpokenName
    {
        get
        {
            return PropertyName == null ? "Property: not chosen. Choose a property" : $"Property: {PropertyWords}";
        }
    }

    public string ComparisonSpokenName
    {
        get
        {
            return Comparison == Comparison.Matches ? $"Comparison: matches the pattern {ValueText}" : $"Comparison: {ComparisonWord} {ValueText}";
        }
    }

    public string RemoveSpokenName
    {
        get
        {
            return $"{(IsWhereClause ? "Remove the condition" : "Remove the requirement")}: {PropertyWords} {ComparisonWord} {ValueText}";
        }
    }

    public string InvalidText
    {
        get
        {
            return $"{_page.ArtifactWords} has no property \"{PropertyWords}\". Choose another property or remove the condition.";
        }
    }

    /// <summary>
    /// What the service is given for this condition.
    /// </summary>
    public ConditionDraft ToDraft()
    {
        return new ConditionDraft(PropertyName ?? string.Empty, Values, Comparison, IsList);
    }

    public ConditionSignature Signature()
    {
        return new ConditionSignature(PropertyName, Comparison, IsList, Values);
    }

    partial void OnIsConflictedChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowsInvalid));
    }

    /// <summary>
    /// Tells every binding that what this condition is made of may have changed: the artifact type changed, or the sentence
    /// was loaded again.
    /// </summary>
    public void RefreshWords()
    {
        OnPropertyChanged(nameof(Descriptor));
        OnPropertyChanged(nameof(IsInvalid));
        OnPropertyChanged(nameof(ShowsInvalid));
        OnPropertyChanged(nameof(IsComplete));
        OnPropertyChanged(nameof(PropertyTip));
        OnPropertyChanged(nameof(InvalidText));
    }

    /// <summary>
    /// Opens the picker of the property. The keyboard opens it with the highlight on the current property.
    /// </summary>
    public void OpenPropertyPicker(bool byKeyboard)
    {
        var entries = new List<PickerEntryViewModel>();
        foreach(var property in _page.PropertiesOffered().OrderBy(property => property.Kind))
        {
            var group = property.Kind == PropertyKind.Syntax ? _quickGroup : _buildGroup;
            entries.Add(new PickerEntryViewModel(property.Name, RuleCatalog.Words(property.Name), RuleCatalog.ValueKind(property), group, property.Name == PropertyName, false));
        }

        PropertyPicker.Open(entries, byKeyboard);
    }

    /// <summary>
    /// Opens the picker of the comparison and the value. Typed text goes into the value field when there is one that takes it;
    /// the answer is whether it did.
    /// </summary>
    public bool OpenComparisonPicker(bool byKeyboard, string? typed = null)
    {
        if(!CanEditComparison)
            return false;

        return ComparisonPicker.Open(byKeyboard, typed);
    }

    /// <summary>
    /// Flips a true or false value: Space on the comparison token of such a property.
    /// </summary>
    public bool FlipBoolean()
    {
        if(Descriptor?.ValueType != PropertyValueType.Boolean || Values.Count != 1)
            return false;

        SetValues(new List<string> { Values[0] == "true" ? "false" : "true" });
        return true;
    }

    public void SetIsOneOf(bool isOneOf)
    {
        SetComparison(isOneOf ? Comparison.IsOneOf : Comparison.Is);
    }

    /// <summary>
    /// Changes how the property is compared and keeps the value where it fits: "is 40" becomes "is at most 40", "is one of 0 1"
    /// becomes "is 0", "is DisposeAsync" becomes "matches DisposeAsync".
    /// </summary>
    public void SetComparison(Comparison comparison)
    {
        if(!CanEditComparison || Comparison == comparison)
            return;

        var keepsMany = comparison is Comparison.IsOneOf or Comparison.IsNot;
        Comparison = comparison;
        if(!keepsMany && Values.Count > 1)
            Values = new List<string> { Values[0] };

        if(Values.Count == 0)
            Values = new List<string> { FirstValueFor(Descriptor) };

        IsList = comparison == Comparison.IsOneOf || (comparison == Comparison.IsNot && Values.Count > 1);

        Changed();
    }

    /// <summary>
    /// Puts back the comparison, its form and the values the condition had, whatever was changed since.
    /// </summary>
    public void Restore(Comparison comparison, bool isList, IReadOnlyList<string> values)
    {
        Comparison = comparison;
        IsList = isList;
        Values = values;
        Changed();
    }

    public void SetValues(IReadOnlyList<string> values)
    {
        Values = values;
        if(Comparison == Comparison.IsNot)
            IsList = values.Count > 1;

        Changed();
    }

    /// <summary>
    /// Puts a property in the condition. When its kind of value is another, the comparison becomes "is" and the value the
    /// first that fits: true, 0, or an empty text.
    /// </summary>
    public void SetProperty(string name)
    {
        var before = Descriptor;
        PropertyName = name;
        var after = Descriptor;
        if(before == null || after == null || before.ValueType != after.ValueType)
        {
            Comparison = Comparison.Is;
            IsList = false;
            Values = new List<string> { FirstValueFor(after) };
        }

        Changed();
    }

    private static string FirstValueFor(PropertyDescriptor? property)
    {
        if(property?.ValueType == PropertyValueType.Boolean)
            return "true";

        if(property?.ValueType == PropertyValueType.Number)
            return "0";

        return property?.AllowedValues.Count > 0 ? property.AllowedValues[0] : string.Empty;
    }

    private bool FitsKind(string value)
    {
        var property = Descriptor;
        if(property?.ValueType == PropertyValueType.Number)
            return long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);

        if(property?.ValueType == PropertyValueType.Boolean)
            return value == "true" || value == "false";

        return true;
    }

    private void Changed()
    {
        OnPropertyChanged(nameof(PropertyWords));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(IsNotEmpty));
        OnPropertyChanged(nameof(IsOneOf));
        OnPropertyChanged(nameof(ValueIsCode));
        OnPropertyChanged(nameof(CodeValueText));
        OnPropertyChanged(nameof(PlainValueText));
        OnPropertyChanged(nameof(ValueIsNotCode));
        OnPropertyChanged(nameof(ShowsInvalid));
        OnPropertyChanged(nameof(RemoveTip));
        OnPropertyChanged(nameof(CanEditComparison));
        OnPropertyChanged(nameof(ComparisonWord));
        OnPropertyChanged(nameof(ValueText));
        OnPropertyChanged(nameof(PropertySpokenName));
        OnPropertyChanged(nameof(ComparisonSpokenName));
        OnPropertyChanged(nameof(RemoveSpokenName));
        RefreshWords();
        _page.EditMade();
    }

    private void OnPropertyDismissed()
    {
        if(IsJustAdded && IsEmpty)
            _page.RemoveCondition(this);
    }

    private void OnPropertyChosen(PickerEntryViewModel entry)
    {
        IsJustAdded = false;
        SetProperty(entry.Key);
    }

    [RelayCommand]
    private void ChooseProperty()
    {
        OpenPropertyPicker(false);
    }

    [RelayCommand]
    private void ChooseComparison()
    {
        OpenComparisonPicker(false);
    }

    [RelayCommand]
    private void Remove()
    {
        _page.RemoveCondition(this);
    }
}
