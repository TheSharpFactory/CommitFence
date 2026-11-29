namespace CF.Tests.Toolchain.Support;

/// <summary>
/// An answer for the builds of one project, or of one framework of it; every other call gets none, and the fixture
/// answers it.
/// </summary>
internal sealed class ProjectBuildAnswer
{
    private readonly string _project;
    private readonly BuildAnswer _answer;
    private readonly string _framework;

    public ProjectBuildAnswer(string project, BuildAnswer answer, string framework = null)
    {
        _project = project;
        _answer = answer;
        _framework = framework;
    }

    public BuildAnswer Answer(BuildCall call)
    {
        if(string.CompareOrdinal(call.Project, _project) != 0)
            return null;

        return _framework == null || string.CompareOrdinal(call.Framework, _framework) == 0 ? _answer : null;
    }
}