using System;

namespace CF.App.Shell;

/// <summary>
/// Disposes the window's model when the window has closed. What a lambda would have captured is its field (rule 15).
/// </summary>
internal sealed class ModelDisposal
{
    private readonly MainWindowViewModel _model;

    public ModelDisposal(MainWindowViewModel model)
    {
        _model = model;
    }

    public void OnClosed(object sender, EventArgs e)
    {
        _model.Dispose();
    }
}