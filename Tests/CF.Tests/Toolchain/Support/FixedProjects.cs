namespace CF.Tests.Toolchain.Support;

/// <summary>
/// The same projects, whatever folder the fixture is made in.
/// </summary>
internal sealed class FixedProjects
{
    private readonly FakeProject[] _projects;

    public FixedProjects(FakeProject[] projects)
    {
        _projects = projects;
    }

    public FakeProject[] Describe(string folder)
    {
        return _projects;
    }
}