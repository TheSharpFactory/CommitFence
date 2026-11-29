using CF.Core.Findings;

namespace CF.App.Settings;

internal sealed class EffectPickerOption
{
    private readonly Parts.EffectKind _selected;

    public EffectPickerOption(Severity? effect, string description, Parts.EffectKind selected)
    {
        Effect = effect;
        Description = description;
        _selected = selected;
        Cell = new StrictnessCellViewModel(effect, false);
    }

    public StrictnessCellViewModel Cell { get; }

    public Severity? Effect { get; }

    public string Description { get; }

    public bool IsCurrent
    {
        get { return Cell.Kind == _selected; }
    }

    public string SpokenName
    {
        get { return $"{Cell.Word}. {Description}" + (IsCurrent ? " Current effect." : string.Empty); }
    }
}