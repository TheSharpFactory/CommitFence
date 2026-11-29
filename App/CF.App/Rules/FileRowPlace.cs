using System;
using System.Collections.Generic;
using CF.App.Parts;
using CF.Core.Code;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CF.App.Rules;

/// <summary>A visible setting in a file rule row and the link to its source.</summary>
internal sealed partial class FileRowPlace : ObservableObject
{
    private readonly FileRulePlace _place;
    private readonly Action<int> _openFile;

    [ObservableProperty]
    public partial bool IsFocused { get; set; }

    [ObservableProperty]
    public partial bool IsDimmed { get; set; }

    public FileRowPlace(FileRulePlace place, bool isEverywhereElse, Action<int> openFile)
    {
        _place = place;
        IsEverywhereElse = isEverywhereElse;
        _openFile = openFile;
        Pattern = new string[] { place.Pattern };
    }

    public bool IsEverywhereElse { get; }

    public EffectKind Kind { get { return Page.FileRulePageViewModel.PlaceKind(_place); } }

    public bool IsBlock { get { return Kind == EffectKind.Block; } }
    public bool IsWarn { get { return Kind == EffectKind.Warn; } }
    public bool IsOff { get { return Kind == EffectKind.Off; } }

    public string Effect { get { return _place.Effect; } }

    public string Where { get { return IsEverywhereElse ? "everywhere else" : "in"; } }

    public IReadOnlyList<string> Pattern { get; }

    public string LineText { get { return $"line {_place.Line}"; } }

    public string LinkName { get { return $"Line {_place.Line} of .editorconfig, {(IsEverywhereElse ? "everywhere else" : _place.Pattern)}, {_place.Setting}"; } }

    public string Section { get { return $"[{_place.Pattern}]"; } }

    public string TipEnd { get { return $" sets it to {_place.Setting}. Opens the file at this line."; } }

    public void ApplyFilter(RuleFilter filter)
    {
        IsDimmed = filter != RuleFilter.All && !FileRuleRowViewModel.MatchesEffect(_place, filter);
    }

    public string SpokenName
    {
        get { return $"{Effect.ToLowerInvariant()} {Where}{(IsEverywhereElse ? "" : " " + _place.Pattern)}, {LineText}"; }
    }

    [RelayCommand]
    private void Open()
    {
        _openFile(_place.Line);
    }
}