using System.Threading.Tasks;
using CF.App.Rules;

namespace CF.App.Tests.Support;

/// <summary>
/// Waits for the next time the Rules screen has listed the rules of .editorconfig, and stops listening once it has.
/// </summary>
internal sealed class FileRulesWait
{
    private readonly RulesViewModel _rules;
    private readonly TaskCompletionSource _done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public FileRulesWait(RulesViewModel rules)
    {
        _rules = rules;
    }

    /// <summary>
    /// Starts listening to the Rules screen.
    /// </summary>
    /// <returns>A task that completes when the rules of .editorconfig arrive.</returns>
    public Task Start()
    {
        _rules.FileRulesArrived += OnFileRulesArrived;

        return _done.Task;
    }

    private void OnFileRulesArrived()
    {
        _rules.FileRulesArrived -= OnFileRulesArrived;
        _done.TrySetResult();
    }
}