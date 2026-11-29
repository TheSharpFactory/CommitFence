using CommunityToolkit.Mvvm.ComponentModel;

namespace CF.App.Rules.Page;

/// <summary>
/// The words of the head of a rule's page and of its sentence's first tokens: the switch, the menu, the artifact, the language
/// and require or forbid, as they are shown and as a screen reader says them.
/// </summary>
internal sealed class RuleTokenWordsViewModel : ObservableObject
{
    private readonly RulePageViewModel _page;

    public RuleTokenWordsViewModel(RulePageViewModel page)
    {
        _page = page;
    }

    public string KindWord
    {
        get
        {
            return _page.IsForbid ? RulePickerEntries.ForbidKey : RulePickerEntries.RequireKey;
        }
    }

    public string KindSpokenName
    {
        get
        {
            return _page.IsForbid ? "The rule forbids. Choose require or forbid" : "The rule requires. Choose require or forbid";
        }
    }

    public string ArtifactTokenText
    {
        get
        {
            return _page.ArtifactName == null ? "choose an artifact" : _page.ArtifactWords;
        }
    }

    public string ArtifactSpokenName
    {
        get
        {
            return $"The rule is for: {(_page.ArtifactName == null ? "not chosen" : _page.ArtifactWords)}";
        }
    }

    public string LanguageSpokenName
    {
        get
        {
            return $"Language: {_page.LanguageText}";
        }
    }

    public string SwitchWord
    {
        get
        {
            return _page.IsOn ? "On" : "Off";
        }
    }

    public string SwitchSpokenName
    {
        get
        {
            return $"{_page.Id}, {_page.Title}";
        }
    }

    public string MoreSpokenName
    {
        get
        {
            return $"More for {_page.Id}";
        }
    }

    /// <summary>
    /// Tells the bindings to read the words again: a part of the page they are made of changed.
    /// </summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(KindWord));
        OnPropertyChanged(nameof(KindSpokenName));
        OnPropertyChanged(nameof(ArtifactTokenText));
        OnPropertyChanged(nameof(ArtifactSpokenName));
        OnPropertyChanged(nameof(LanguageSpokenName));
        OnPropertyChanged(nameof(SwitchWord));
        OnPropertyChanged(nameof(SwitchSpokenName));
        OnPropertyChanged(nameof(MoreSpokenName));
    }
}