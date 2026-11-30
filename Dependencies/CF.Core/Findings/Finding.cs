using CF.Core.Code;

namespace CF.Core.Findings;

/// <summary>
/// One thing the review found wrong.
/// </summary>
public sealed class Finding
{
    /// <summary>
    /// The identifier of the rule that was broken.
    /// </summary>
    public string RuleId { get; init; }

    /// <summary>
    /// What produced the finding.
    /// </summary>
    public FindingSource Source { get; init; }

    /// <summary>
    /// How serious it is.
    /// </summary>
    public Severity Severity { get; init; }

    /// <summary>The build's severity word when the file sets the rule, before strictness is applied.</summary>
    public string FileSeverity { get; init; }

    /// <summary>Whether the finding reports a compiler error that prevents the code from compiling.</summary>
    public bool IsCompileError
    {
        get { return Source == FindingSource.Compiler && Severity == Severity.Block && Reach == null; }
    }

    /// <summary>
    /// The identifier of the language, such as csharp.
    /// </summary>
    public string Language { get; init; }

    /// <summary>
    /// The project the file was compiled in, when known.
    /// </summary>
    public string Project { get; init; }

    /// <summary>
    /// The target framework of that project, when known.
    /// </summary>
    public string TargetFramework { get; init; }

    /// <summary>The project file relative to the tree, from the build that produced the finding.</summary>
    public string ProjectFile { get; init; }

    /// <summary>The framework of that build, even if the finding was merged with other builds for display.</summary>
    public string BuildFramework { get; init; }

    /// <summary>The identifier of a build diagnostic this finding replaces when reported.</summary>
    internal string CoveredRuleId { get; init; }

    /// <summary>The message of the build diagnostic this finding replaces when reported.</summary>
    internal string CoveredMessage { get; init; }

    /// <summary>
    /// The file, when the finding has a place.
    /// </summary>
    public string File { get; init; }

    /// <summary>
    /// The line, counted from 1, when the finding has a place.
    /// </summary>
    public int? Line { get; init; }

    /// <summary>
    /// The column, counted from 1, when the finding has a place.
    /// </summary>
    public int? Column { get; init; }

    /// <summary>
    /// What is wrong, in a sentence.
    /// </summary>
    public string Message { get; init; }

    /// <summary>
    /// Why the team has the rule, when the rule says.
    /// </summary>
    public string Why { get; init; }

    /// <summary>
    /// The lines whose change makes the finding count, when they are not just the place: the artifact's own span and
    /// what its properties were read from.
    /// </summary>
    public ArtifactReach Reach { get; init; }

    /// <summary>
    /// The same finding, said to hold for these projects and target frameworks only.
    /// </summary>
    /// <param name="project">The projects the finding holds for.</param>
    /// <param name="targetFramework">The target frameworks the finding holds for.</param>
    /// <returns>A copy of the finding with the projects and target frameworks replaced.</returns>
    public Finding HoldingFor(string project, string targetFramework)
    {
        return new Finding
        {
            RuleId = RuleId,
            Source = Source,
            Severity = Severity,
            Language = Language,
            Project = project,
            TargetFramework = targetFramework,
            File = File,
            Line = Line,
            Column = Column,
            Message = Message,
            Why = Why,
            Reach = Reach,
            FileSeverity = FileSeverity,
            ProjectFile = ProjectFile,
            BuildFramework = BuildFramework,
            CoveredRuleId = CoveredRuleId,
            CoveredMessage = CoveredMessage
        };
    }

    internal Finding WithSeverity(Severity severity)
    {
        return new Finding
        {
            RuleId = RuleId,
            Source = Source,
            Severity = severity,
            Language = Language,
            Project = Project,
            TargetFramework = TargetFramework,
            File = File,
            Line = Line,
            Column = Column,
            Message = Message,
            Why = Why,
            Reach = Reach,
            FileSeverity = FileSeverity,
            ProjectFile = ProjectFile,
            BuildFramework = BuildFramework,
            CoveredRuleId = CoveredRuleId,
            CoveredMessage = CoveredMessage
        };
    }

    /// <summary>
    /// The same finding, reported under another path of the same file.
    /// </summary>
    /// <param name="path">The path the finding is reported under.</param>
    /// <returns>A copy of the finding with the file replaced.</returns>
    internal Finding InFile(string path)
    {
        return new Finding
        {
            RuleId = RuleId,
            Source = Source,
            Severity = Severity,
            Language = Language,
            Project = Project,
            TargetFramework = TargetFramework,
            File = path,
            Line = Line,
            Column = Column,
            Message = Message,
            Why = Why,
            Reach = Reach,
            FileSeverity = FileSeverity,
            ProjectFile = ProjectFile,
            BuildFramework = BuildFramework,
            CoveredRuleId = CoveredRuleId,
            CoveredMessage = CoveredMessage
        };
    }
}