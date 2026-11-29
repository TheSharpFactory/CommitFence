using CF.Core.Rules;

namespace CF.Tests.Rules.Support;

/// <summary>
/// Returns a fixed strictness value when passed as a method group to <c>SettingsService.ChangeStrictness</c>.
/// </summary>
internal sealed class StrictnessChoice
{
    private readonly Strictness _target;

    public StrictnessChoice(Strictness target)
    {
        _target = target;
    }

    public Strictness Apply(Strictness current)
    {
        return _target;
    }
}