using CF.Core.Findings;

namespace CF.App.Settings;

internal sealed class EffectPickerOption(Severity? effect, string description, Parts.EffectKind selected)
{
    public StrictnessCellViewModel Cell { get; } = new StrictnessCellViewModel(effect, false);

    public Severity? Effect { get; } = effect;

    public string Description { get; } = description;

    public bool IsCurrent { get { return Cell.Kind == selected; } }

    public string SpokenName { get { return $"{Cell.Word}. {Description}" + (IsCurrent ? " Current effect." : string.Empty); } }
}