using System;
using CF.Core.Findings;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CF.App.Settings;

/// <summary>An editable severity word and its last saved effect.</summary>
internal sealed partial class EffectEditorViewModel : ObservableObject
{
    private readonly Action<string, Severity?> _save;

    public EffectEditorViewModel(string word, Action<string, Severity?> save)
    {
        Word = word;
        _save = save;
    }

    public string Word { get; }

    public string Name
    {
        get { return Word + " effect"; }
    }

    [ObservableProperty]
    public partial StrictnessCellViewModel Cell { get; set; } = new StrictnessCellViewModel(null, true);

    public void Choose(Severity? effect)
    {
        _save(Word, effect);
    }
}