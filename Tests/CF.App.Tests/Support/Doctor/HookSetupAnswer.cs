using CF.Core.Setup;

namespace CF.App.Tests.Support.Doctor;

/// <summary>
/// The diagnosis of a repository whose pre-push hook is set up the way the test says: the report names the folder it is asked about.
/// </summary>
internal sealed class HookSetupAnswer
{
    private readonly bool _managed;
    private readonly bool _added;

    public HookSetupAnswer(bool managed, bool added)
    {
        _managed = managed;
        _added = added;
    }

    public DoctorReport Answer(string folder)
    {
        return FakeDoctorService.HookSetupReport(new HookSetupSample
        {
            Folder = folder,
            Managed = _managed,
            Added = _added
        });
    }
}