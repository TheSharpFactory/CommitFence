using System.Collections.Generic;
using System.ComponentModel;

namespace CF.App.Tests.Support.Review;

/// <summary>
/// The names of the properties a model said had changed, in the order it said them.
/// </summary>
internal sealed class ChangedPropertyNames
{
    private readonly List<string> _names = new List<string>();

    public IReadOnlyList<string> Names
    {
        get { return _names; }
    }

    public void OnChanged(object sender, PropertyChangedEventArgs change)
    {
        _names.Add(change.PropertyName);
    }
}