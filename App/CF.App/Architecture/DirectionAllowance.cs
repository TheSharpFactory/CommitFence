namespace CF.App.Architecture;

/// <summary>Allows a direction from the module that opened the picker.</summary>
internal sealed class DirectionAllowance
{
    private readonly ArchitectureViewModel _model;
    private readonly string _from;

    public DirectionAllowance(ArchitectureViewModel model, string from)
    {
        _model = model;
        _from = from;
    }

    public void Choose(string to)
    {
        _model.SetDirection(_from, to, true);
    }
}