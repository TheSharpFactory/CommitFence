using System;
using System.ComponentModel;
using System.Threading.Tasks;
using CF.App.Rules;
using CF.App.Rules.Page;

namespace CF.App.Tests.Support;

/// <summary>
/// Waits for something the interface does by itself, by the signal it gives: never for a length of time. The limit is only the
/// end of a test that would otherwise hang.
/// </summary>
internal static class Signals
{
    private static readonly TimeSpan _limit = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Completes when the condition holds, checked now and after each change of a property of the source.
    /// </summary>
    public static Task Until(INotifyPropertyChanged source, Func<bool> condition)
    {
        if(condition())
            return Task.CompletedTask;

        return new PropertyConditionWait(source, condition).Start().WaitAsync(_limit);
    }

    /// <summary>
    /// Completes the next time the rules of .editorconfig have been listed and are in the list. Ask before the listing is started.
    /// </summary>
    public static Task FileRulesArrived(RulesViewModel rules)
    {
        return new FileRulesWait(rules).Start().WaitAsync(_limit);
    }

    /// <summary>
    /// Completes the next time Try it shows an answer. Ask before the answer is asked for.
    /// </summary>
    public static Task Shown(TryItViewModel tryIt)
    {
        return new TryItShownWait(tryIt).Start().WaitAsync(_limit);
    }

    /// <summary>
    /// Completes when Try it is not running a rule any more (at once when it is not).
    /// </summary>
    public static Task Idle(TryItViewModel tryIt)
    {
        return Until(tryIt, new TryItNotBusy(tryIt).Holds);
    }
}