using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using CF.Core.Code;
using CF.Core.Rules;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Rules.Page;

/// <summary>
/// The picker a comparison token opens: the comparisons that fit the property's type (only those; one that does not fit is not
/// there), a hairline, then the value: the two entries true and false, a field for a number, a text or a pattern, a list of
/// fields for several values, or the property's own values to tick.
/// </summary>
internal sealed partial class ComparisonPickerViewModel : ObservableObject
{
    private static string BetweenKey { get; } = "Between";

    private readonly ConditionViewModel _condition;
    private bool _discard;
    private Comparison _comparisonWhenOpened;
    private bool _isListWhenOpened;
    private IReadOnlyList<string> _valuesWhenOpened = new List<string>();
    private bool _isRangeWhenOpened;

    public ComparisonPickerViewModel(ConditionViewModel condition)
    {
        _condition = condition;
    }

    /// <summary>
    /// Raised after the comparison changed, so that the keyboard goes to the value.
    /// </summary>
    public event Action ValueFocusRequested;

    /// <summary>
    /// Raised to put the keyboard in the field of one row of the value list.
    /// </summary>
    public event Action<ValueRowViewModel> RowFocusRequested;

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    public partial bool ShowsComparisons { get; set; }

    [ObservableProperty]
    public partial bool ShowsField { get; set; }

    [ObservableProperty]
    public partial bool ShowsEntries { get; set; }

    [ObservableProperty]
    public partial bool ShowsList { get; set; }

    [ObservableProperty]
    public partial bool ShowsRange { get; set; }

    [ObservableProperty]
    public partial string RangeLowText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RangeHighText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool FieldIsPattern { get; set; }

    [ObservableProperty]
    public partial bool FieldIsNumber { get; set; }

    [ObservableProperty]
    public partial string FieldText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool FieldIsRefused { get; set; }

    [ObservableProperty]
    public partial string RefusalText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string AddRowText { get; set; } = "Add a value";

    public ObservableCollection<PickerEntryViewModel> Comparisons { get; } = new ObservableCollection<PickerEntryViewModel>();

    public ObservableCollection<PickerEntryViewModel> ValueEntries { get; } = new ObservableCollection<PickerEntryViewModel>();

    public ObservableCollection<ValueRowViewModel> Rows { get; } = new ObservableCollection<ValueRowViewModel>();

    /// <summary>
    /// What the two ends of a range say, under their boxes: both numbers count.
    /// </summary>
    public string RangeNote
    {
        get
        {
            var low = "0";
            var high = "0";

            if(RangeLowText.Length > 0)
                low = RangeLowText;

            if(RangeHighText.Length > 0)
                high = RangeHighText;

            return $"Both ends count: {_condition.Article} {_condition.ArtifactWords} with {low} or {high} {_condition.PropertyUnit} is in.";
        }
    }

    /// <summary>
    /// Why the token this picker belongs to is refused: the comparison cannot hold with another, or no code can meet it.
    /// </summary>
    public string ConflictReason
    {
        get
        {
            return _condition.ConflictReason;
        }
    }

    public bool HasConflictReason
    {
        get
        {
            return ConflictReason != null;
        }
    }

    /// <summary>
    /// What a screen reader says with each box of a range: why the ends typed were refused, or why the token is refused.
    /// </summary>
    public string RangeHelp
    {
        get
        {
            if(FieldIsRefused)
                return RefusalText;

            return ConflictReason;
        }
    }

    public bool HasRefusal
    {
        get
        {
            return FieldIsRefused;
        }
    }

    public string FieldName
    {
        get
        {
            if(FieldIsPattern)
                return "Pattern";

            if(FieldIsNumber)
                return "Number";

            return "Value";
        }
    }

    /// <summary>
    /// Whether the range picker is open holding an edit that the condition does not hold yet.
    /// </summary>
    public bool HasPendingChange
    {
        get
        {
            return IsOpen && ShowsRange && RangeHasChanged();
        }
    }

    /// <summary>
    /// Why the ends typed cannot be kept, while the picker holds an edit of a range; nothing when it holds none or the edit is good.
    /// </summary>
    public string PendingProblem
    {
        get
        {
            if(!HasPendingChange)
                return null;

            return RangeRefusal(RangeLowText.Trim(), RangeHighText.Trim());
        }
    }

    /// <summary>
    /// Whether the condition holds several values to compare with: a range holds two numbers but compares with neither as a list.
    /// </summary>
    private bool ManyValues
    {
        get
        {
            return !_condition.IsRange && _condition.Values.Count > 1;
        }
    }

    public void ReasonChanged()
    {
        OnPropertyChanged(nameof(ConflictReason));
        OnPropertyChanged(nameof(HasConflictReason));
        OnPropertyChanged(nameof(RangeHelp));
    }

    public bool Open(bool byKeyboard, string typed = null)
    {
        _discard = false;
        _comparisonWhenOpened = _condition.Comparison;
        _isListWhenOpened = _condition.IsList;
        _isRangeWhenOpened = _condition.IsRange;
        _valuesWhenOpened = _condition.Values;
        Fill();

        var taken = typed != null && ShowsField && (!FieldIsNumber || NumberTyping.AllDigits(typed));

        if(taken)
            FieldText = typed;

        if(byKeyboard)
            HighlightCurrent();

        IsOpen = true;

        return typed == null || taken;
    }

    /// <summary>
    /// Closes. A list of values that is complete is kept; anything else typed is dropped.
    /// </summary>
    public void Close()
    {
        IsOpen = false;
    }

    /// <summary>
    /// Closes with Esc: nothing typed is kept, and the comparison and the value are the ones the condition had when the picker
    /// opened.
    /// </summary>
    public void Escape()
    {
        var wasOpen = IsOpen;

        _discard = true;
        IsOpen = false;

        if(wasOpen)
            _condition.Restore(_comparisonWhenOpened, _isListWhenOpened, _valuesWhenOpened, _isRangeWhenOpened);
    }

    /// <summary>
    /// Keeps what is typed in the field of a number, a text or a pattern, and closes. What does not fit is not kept: the field says
    /// why.
    /// </summary>
    public void CommitField()
    {
        var text = FieldText.Trim();
        var refusal = Refusal(text);

        if(refusal != null)
        {
            Refuse(refusal);
            return;
        }

        FieldIsRefused = false;
        _condition.SetValues(new List<string> { text });
        IsOpen = false;
    }

    /// <summary>
    /// Keeps the two ends of a range and closes. An end that is not a number is not kept: the picker says why. Whether the range can
    /// be met is for the page to say, under its sentence.
    /// </summary>
    public bool CommitRange()
    {
        var low = RangeLowText.Trim();
        var high = RangeHighText.Trim();
        var refusal = RangeRefusal(low, high);

        if(refusal != null)
        {
            Refuse(refusal);
            return false;
        }

        FieldIsRefused = false;
        _condition.SetValues(new List<string> { low, high });
        IsOpen = false;

        return true;
    }

    /// <summary>
    /// Up and Down in one end of a range change it by one; a count is never below 0.
    /// </summary>
    public void StepRange(bool high, int delta)
    {
        if(high)
        {
            RangeHighText = NumberTyping.Stepped(RangeHighText, delta);
        }
        else
        {
            RangeLowText = NumberTyping.Stepped(RangeLowText, delta);
        }
    }

    /// <summary>
    /// Keeps the values of the list and closes: an empty row is dropped; a value that does not fit is not kept and its row says why.
    /// </summary>
    public bool CommitList()
    {
        var filled = FilledRows();

        if(filled.Count == 0)
        {
            Refuse(NothingTypedWords());
            Rows[0].IsRefused = true;
            return false;
        }

        var refused = FirstRefusedRow(filled);

        if(refused != null)
        {
            refused.IsRefused = true;
            Refuse(Refusal(refused.Text.Trim()));
            return false;
        }

        var values = new List<string>();

        foreach(var row in filled)
        {
            values.Add(row.Text.Trim());
        }

        FieldIsRefused = false;
        _condition.SetValues(values);
        IsOpen = false;

        return true;
    }

    /// <summary>
    /// Enter in a row: the next row, or, in an empty last row, the end of the list.
    /// </summary>
    public void EnterInRow(ValueRowViewModel row)
    {
        var index = Rows.IndexOf(row);

        if(row.Text.Trim().Length == 0 && index == Rows.Count - 1 && Rows.Count > 1)
        {
            Rows.Remove(row);
            RefreshRowNames();
            RefreshComparisonNames();
            CommitList();
            return;
        }

        if(index < Rows.Count - 1)
        {
            RequestRowFocus(Rows[index + 1]);
            return;
        }

        AddRow();
    }

    /// <summary>
    /// Up and Down move between the rows.
    /// </summary>
    public void MoveRow(ValueRowViewModel row, int step)
    {
        var target = Rows.IndexOf(row) + step;

        if(target >= 0 && target < Rows.Count)
            RequestRowFocus(Rows[target]);
    }

    /// <summary>
    /// Delete on an empty row takes the row away; there is always one.
    /// </summary>
    public bool RemoveEmptyRow(ValueRowViewModel row)
    {
        if(row.Text.Length > 0)
            return false;

        RemoveRow(row);

        return true;
    }

    public void RemoveRow(ValueRowViewModel row)
    {
        var index = Rows.IndexOf(row);

        if(index < 0)
            return;

        Rows.Remove(row);

        if(Rows.Count == 0)
            Rows.Add(new ValueRowViewModel(this, string.Empty));

        RefreshRowNames();
        RefreshComparisonNames();
        RequestRowFocus(Rows[Math.Min(index, Rows.Count - 1)]);
    }

    /// <summary>
    /// A row's text changed: digits only in a row of numbers, and a refusal that was shown goes.
    /// </summary>
    public void RowTyped(ValueRowViewModel row)
    {
        if(FieldIsNumber && NumberTyping.Characters(row.Text) != row.Text)
            row.Text = NumberTyping.Characters(row.Text);

        FieldIsRefused = false;
        RefreshComparisonNames();
    }

    /// <summary>
    /// Up and Down in the field of a number change it by one; a count is never below 0.
    /// </summary>
    public void Step(int delta)
    {
        if(!FieldIsNumber)
            return;

        FieldText = NumberTyping.Stepped(FieldText, delta);
    }

    /// <summary>
    /// Moves the highlight over the comparisons and the values, in the order they are drawn.
    /// </summary>
    public void MoveHighlight(int step)
    {
        var all = HighlightOrder();

        if(all.Count == 0)
            return;

        var target = Math.Clamp(IndexOfHighlighted(all) + step, 0, all.Count - 1);

        foreach(var entry in all)
        {
            entry.IsHighlighted = false;
        }

        all[target].IsHighlighted = true;
    }

    public void ChooseHighlighted()
    {
        var all = HighlightOrder();
        var index = IndexOfHighlighted(all);

        if(index < 0)
            return;

        var entry = all[index];

        if(Comparisons.Contains(entry))
        {
            ChooseComparison(entry);
        }
        else
        {
            ChooseValue(entry);
        }
    }

    partial void OnFieldTextChanged(string value)
    {
        FieldIsRefused = false;

        if(FieldIsNumber && NumberTyping.Characters(value) != value)
            FieldText = NumberTyping.Characters(value);
    }

    partial void OnFieldIsRefusedChanged(bool value)
    {
        OnPropertyChanged(nameof(HasRefusal));
        OnPropertyChanged(nameof(RangeHelp));
    }

    partial void OnRefusalTextChanged(string value)
    {
        OnPropertyChanged(nameof(RangeHelp));
    }

    partial void OnRangeLowTextChanged(string value)
    {
        RangeTyped(nameof(RangeLowText), value);
    }

    partial void OnRangeHighTextChanged(string value)
    {
        RangeTyped(nameof(RangeHighText), value);
    }

    partial void OnIsOpenChanged(bool value)
    {
        if(!value && !_discard)
        {
            if(ShowsList)
            {
                CommitList();
            }
            else if(ShowsRange)
            {
                KeepRangeIfNumbers();
            }
        }

        _condition.PendingChanged();
    }

    private static bool HoldsMany(Comparison comparison)
    {
        return comparison == Comparison.IsOneOf || comparison == Comparison.IsNot;
    }

    private static PropertyValueType ValueTypeOf(PropertyDescriptor property)
    {
        if(property == null)
            return PropertyValueType.Text;

        return property.ValueType;
    }

    private static IEnumerable<string> ValuesToOffer(PropertyDescriptor property)
    {
        if(property == null)
            return new List<string>();

        if(property.ValueType == PropertyValueType.Boolean)
            return new string[] { "true", "false" };

        if(property.AllowedValues == null)
            return new List<string>();

        return property.AllowedValues;
    }

    private static int IndexOfHighlighted(List<PickerEntryViewModel> entries)
    {
        for(var i = 0; i < entries.Count; i++)
        {
            if(entries[i].IsHighlighted)
                return i;
        }

        return -1;
    }

    private void RangeTyped(string which, string value)
    {
        var kept = NumberTyping.Characters(value);

        if(kept != value)
        {
            if(which == nameof(RangeLowText))
            {
                RangeLowText = kept;
            }
            else
            {
                RangeHighText = kept;
            }

            return;
        }

        FieldIsRefused = false;
        OnPropertyChanged(nameof(RangeNote));
        _condition.PendingChanged();
    }

    private void KeepRangeIfNumbers()
    {
        if(!RangeHasChanged())
            return;

        var low = RangeLowText.Trim();
        var high = RangeHighText.Trim();

        if(RangeRefusal(low, high) == null)
            _condition.SetValues(new List<string> { low, high });
    }

    /// <summary>
    /// Whether the two ends typed differ from the ones the condition holds: untouched ends are never written back.
    /// </summary>
    private bool RangeHasChanged()
    {
        var values = _condition.Values;

        return values.Count != 2 || values[0] != RangeLowText.Trim() || values[1] != RangeHighText.Trim();
    }

    [RelayCommand]
    private void ChooseComparison(PickerEntryViewModel entry)
    {
        if(entry.IsDisabled)
            return;

        if(entry.Key == BetweenKey)
        {
            _condition.MakeRange();
        }
        else
        {
            _condition.SetComparison(Enum.Parse<Comparison>(entry.Key));
        }

        Fill();

        foreach(var candidate in Comparisons)
        {
            if(candidate.Key == entry.Key)
                candidate.IsHighlighted = true;
        }

        if(ValueFocusRequested != null)
            ValueFocusRequested();
    }

    [RelayCommand]
    private void ChooseValue(PickerEntryViewModel entry)
    {
        if(!HoldsMany(_condition.Comparison))
        {
            _condition.SetValues(new List<string> { entry.Key });
            IsOpen = false;
            return;
        }

        var chosen = new List<string>();

        foreach(var value in _condition.Values)
        {
            if(value.Length > 0)
                chosen.Add(value);
        }

        if(!chosen.Remove(entry.Key))
            chosen.Add(entry.Key);

        if(chosen.Count == 0)
            return;

        _condition.SetValues(chosen);
        Fill();
    }

    [RelayCommand]
    private void AddRow()
    {
        var row = new ValueRowViewModel(this, string.Empty);

        Rows.Add(row);
        RefreshRowNames();
        RequestRowFocus(row);
    }

    private void RequestRowFocus(ValueRowViewModel row)
    {
        if(RowFocusRequested != null)
            RowFocusRequested(row);
    }

    /// <summary>
    /// Highlights the entry that holds now, for the keyboard.
    /// </summary>
    private void HighlightCurrent()
    {
        foreach(var entry in Comparisons)
        {
            if(entry.IsCurrent)
            {
                entry.IsHighlighted = true;
                return;
            }
        }

        foreach(var entry in ValueEntries)
        {
            if(entry.IsCurrent)
            {
                entry.IsHighlighted = true;
                return;
            }
        }
    }

    private void RefreshRowNames()
    {
        foreach(var row in Rows)
        {
            row.RefreshNames();
        }
    }

    /// <summary>
    /// The rows of the list that hold a value.
    /// </summary>
    private List<ValueRowViewModel> FilledRows()
    {
        var filled = new List<ValueRowViewModel>();

        foreach(var row in Rows)
        {
            if(row.Text.Trim().Length > 0)
                filled.Add(row);
        }

        return filled;
    }

    private ValueRowViewModel FirstRefusedRow(List<ValueRowViewModel> rows)
    {
        foreach(var row in rows)
        {
            if(Refusal(row.Text.Trim()) != null)
                return row;
        }

        return null;
    }

    /// <summary>
    /// The entries that can be chosen, in the order they are drawn: the comparisons, then the values.
    /// </summary>
    private List<PickerEntryViewModel> HighlightOrder()
    {
        var order = new List<PickerEntryViewModel>();

        if(ShowsComparisons)
            AddEnabled(order, Comparisons);

        if(ShowsEntries)
            AddEnabled(order, ValueEntries);

        return order;
    }

    private static void AddEnabled(List<PickerEntryViewModel> order, ObservableCollection<PickerEntryViewModel> entries)
    {
        foreach(var entry in entries)
        {
            if(!entry.IsDisabled)
                order.Add(entry);
        }
    }

    private void Refuse(string words)
    {
        RefusalText = words;
        FieldIsRefused = true;
    }

    /// <summary>
    /// Why this text cannot be the value now, or nothing when it can.
    /// </summary>
    private string Refusal(string text)
    {
        if(_condition.Comparison == Comparison.Matches)
        {
            if(text.Length == 0)
                return "Type a pattern, like *Async.";

            return null;
        }

        if(ValueTypeOf(_condition.Descriptor) == PropertyValueType.Number)
        {
            if(NumberTyping.IsNumber(text))
                return null;

            return "Type a number.";
        }

        if(text.Length == 0)
            return "Type a value.";

        return null;
    }

    /// <summary>
    /// Why these two ends cannot be a range, or nothing when they can: each is a number, and the lower is not above the upper.
    /// </summary>
    private string RangeRefusal(string low, string high)
    {
        var refusal = Refusal(low);

        if(refusal != null)
            return refusal;

        refusal = Refusal(high);

        if(refusal != null)
            return refusal;

        if(long.Parse(low, CultureInfo.InvariantCulture) > long.Parse(high, CultureInfo.InvariantCulture))
            return "The lower end must not be above the upper end.";

        return null;
    }

    private string NothingTypedWords()
    {
        if(ValueTypeOf(_condition.Descriptor) == PropertyValueType.Number)
            return "Type a number.";

        return "Type a value.";
    }

    private void Fill()
    {
        var property = _condition.Descriptor;
        var type = ValueTypeOf(property);

        FillComparisons(property, type);
        FillValueEntries(property);

        var comparisonNow = _condition.Comparison;
        var many = HoldsMany(comparisonNow);

        ShowsRange = _condition.IsRange;
        ShowsList = !ShowsEntries && many && !ShowsRange;
        ShowsField = !ShowsEntries && !many && !ShowsRange;
        FieldIsPattern = comparisonNow == Comparison.Matches;
        FieldIsNumber = type == PropertyValueType.Number && !FieldIsPattern;
        AddRowText = AddRowWords(property);
        FieldText = string.Join(" ", _condition.Values);
        RangeLowText = RangeEnd(0);
        RangeHighText = RangeEnd(1);
        FieldIsRefused = false;
        FillRows();
        RefreshComparisonNames();
        OnPropertyChanged(nameof(FieldName));
        OnPropertyChanged(nameof(RangeNote));
    }

    private void FillComparisons(PropertyDescriptor property, PropertyValueType type)
    {
        Comparisons.Clear();

        var offered = RuleComparisons.For(type);

        foreach(var comparison in offered)
        {
            Comparisons.Add(new PickerEntryViewModel(new PickerEntryParts
            {
                Key = comparison.ToString(),
                Name = RuleSentence.ComparisonWords(comparison, comparison == Comparison.IsNot && ManyValues),
                KindText = ComparisonNotes.For(comparison, property, ManyValues),
                Group = string.Empty,
                IsCurrent = comparison == _condition.Comparison && !_condition.IsRange,
                IsDisabled = false
            }));
        }

        if(type == PropertyValueType.Number)
            Comparisons.Add(BetweenEntry());

        ShowsComparisons = offered.Count > 1;
    }

    private PickerEntryViewModel BetweenEntry()
    {
        var blocked = _condition.HasOtherConditionsOnProperty && !_condition.IsRange;
        var note = "from one number to another";

        if(blocked)
            note = "another condition is on this property";

        return new PickerEntryViewModel(new PickerEntryParts
        {
            Key = BetweenKey,
            Name = "is between",
            KindText = note,
            Group = string.Empty,
            IsCurrent = _condition.IsRange,
            IsDisabled = blocked
        });
    }

    /// <summary>
    /// Whether the condition holds a value now.
    /// </summary>
    private bool ConditionHolds(string value)
    {
        foreach(var held in _condition.Values)
        {
            if(held == value)
                return true;
        }

        return false;
    }

    private void FillValueEntries(PropertyDescriptor property)
    {
        ValueEntries.Clear();

        foreach(var value in ValuesToOffer(property))
        {
            ValueEntries.Add(new PickerEntryViewModel(new PickerEntryParts
            {
                Key = value,
                Name = value,
                KindText = string.Empty,
                Group = string.Empty,
                IsCurrent = ConditionHolds(value),
                IsDisabled = false
            }));
        }

        ShowsEntries = ValueEntries.Count > 0;
    }

    /// <summary>
    /// The words of the button that adds a row: a name when the property is the name of something.
    /// </summary>
    private static string AddRowWords(PropertyDescriptor property)
    {
        if(property != null && property.ValueType == PropertyValueType.Text && property.Name.Contains("name", StringComparison.OrdinalIgnoreCase))
            return "Add a name";

        return "Add a value";
    }

    /// <summary>
    /// One end of the range the condition holds, or nothing while the picker is not about a range.
    /// </summary>
    private string RangeEnd(int index)
    {
        if(ShowsRange && _condition.Values.Count > index)
            return _condition.Values[index];

        return string.Empty;
    }

    /// <summary>
    /// How many values the sentence would have now: the filled rows of a list being edited, else the values the condition holds.
    /// </summary>
    private int ValueCountNow()
    {
        if(ShowsList)
            return FilledRows().Count;

        if(_condition.IsRange)
            return 1;

        return _condition.Values.Count;
    }

    /// <summary>
    /// "is not" says "is none of" once there are two values, in the entry as on the token.
    /// </summary>
    private void RefreshComparisonNames()
    {
        foreach(var entry in Comparisons)
        {
            if(entry.Key == nameof(Comparison.IsNot))
                entry.Name = RuleSentence.ComparisonWords(Comparison.IsNot, ValueCountNow() > 1);
        }
    }

    private void FillRows()
    {
        Rows.Clear();

        if(!ShowsList)
            return;

        foreach(var value in _condition.Values)
        {
            Rows.Add(new ValueRowViewModel(this, value));
        }

        if(Rows.Count == 0)
            Rows.Add(new ValueRowViewModel(this, string.Empty));

        RefreshRowNames();
    }
}