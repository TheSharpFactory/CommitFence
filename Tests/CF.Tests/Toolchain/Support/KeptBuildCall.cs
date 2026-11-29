namespace CF.Tests.Toolchain.Support;

/// <summary>
/// One compile the scenario of the kept evidence was asked for, and whether the output of the project was already
/// there.
/// </summary>
internal sealed record KeptBuildCall
{
    public KeptBuildCall(string project, bool outputExisted)
    {
        Project = project;
        OutputExisted = outputExisted;
    }

    public string Project { get; }

    public bool OutputExisted { get; }
}