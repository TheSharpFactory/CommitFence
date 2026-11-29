using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using Avalonia.Headless.XUnit;
using CF.App.Tests.Support;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The folder or project file a folder review is of: what the screen is told when the person picks another one.
/// </summary>
public sealed class ReviewFolderTargetTests
{
    private readonly List<string> _changed = new List<string>();

    /// <summary>
    /// Picking another folder announces the new path, so that the tooltip of the folder button, which shows the whole
    /// path, does not keep the one before.
    /// </summary>
    [AvaloniaFact]
    public void PickingAFolderAnnouncesItsPath()
    {
        using(var host = new ReviewHost())
        {
            var picked = Path.Combine(host.RepositoryPath, "src");

            host.Model.Picker.PropertyChanged += OnPickerChanged;
            host.Model.UseTarget(picked);

            Assert.Equal(picked, host.Model.Picker.Target);
            Assert.Contains(nameof(host.Model.Picker.Target), _changed);
        }
    }

    private void OnPickerChanged(object sender, PropertyChangedEventArgs e)
    {
        _changed.Add(e.PropertyName);
    }
}
