using CF.Core.Services;
using CF.Core.Setup;

namespace CF.App.Doctor;

/// <summary>
/// Adds the CommitFence hook line to one repository hook file on a background thread.
/// </summary>
internal sealed class HookLineAddWork
{
    private readonly ISetupService _setup;
    private readonly string _path;
    private readonly HookAddition _addition;

    public HookLineAddWork(ISetupService setup, string path, HookAddition addition)
    {
        _setup = setup;
        _path = path;
        _addition = addition;
    }

    public SetupReport Run()
    {
        return _setup.AddHookLine(_path, _addition);
    }
}