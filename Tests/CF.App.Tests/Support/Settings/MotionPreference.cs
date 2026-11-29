namespace CF.App.Tests.Support.Settings;

/// <summary>
/// The motion preference of the system as a test decides it: reduced or not.
/// </summary>
internal sealed class MotionPreference
{
    private readonly bool _reduced;

    public MotionPreference(bool reduced)
    {
        _reduced = reduced;
    }

    public bool IsReduced()
    {
        return _reduced;
    }
}