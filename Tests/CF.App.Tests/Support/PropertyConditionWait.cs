using System;
using System.ComponentModel;
using System.Threading.Tasks;

namespace CF.App.Tests.Support;

/// <summary>
/// Waits until a condition holds, checking it after each change of a property of the source, and stops listening once it does.
/// </summary>
internal sealed class PropertyConditionWait
{
    private readonly INotifyPropertyChanged _source;
    private readonly Func<bool> _condition;
    private readonly TaskCompletionSource _done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public PropertyConditionWait(INotifyPropertyChanged source, Func<bool> condition)
    {
        _source = source;
        _condition = condition;
    }

    /// <summary>
    /// Starts listening to the source.
    /// </summary>
    /// <returns>A task that completes when the condition holds.</returns>
    public Task Start()
    {
        _source.PropertyChanged += OnPropertyChanged;

        return _done.Task;
    }

    private void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
        if(!_condition())
            return;

        _source.PropertyChanged -= OnPropertyChanged;
        _done.TrySetResult();
    }
}