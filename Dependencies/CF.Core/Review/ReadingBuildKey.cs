namespace CF.Core.Review;

/// <summary>Identifies a build by project and target framework.</summary>
internal readonly record struct ReadingBuildKey
{
    public ReadingBuildKey(string project, string targetFramework)
    {
        Project = project;
        TargetFramework = targetFramework;
    }

    public string Project { get; }

    public string TargetFramework { get; }
}