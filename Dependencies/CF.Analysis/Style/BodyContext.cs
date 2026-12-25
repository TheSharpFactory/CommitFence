using CF.Core.Rules;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Style;

/// <summary>
/// What the checks of bodies look at while one source file is walked. It holds the file's model, so it is dropped with the
/// walk and never kept in a result.
/// </summary>
internal sealed class BodyContext
{
    public BodyContext(BodyOptions options, ProjectContext project, SemanticModel model)
    {
        Options = options;
        Project = project;
        Model = model;
    }

    /// <summary>The checks as they hold for the file.</summary>
    public BodyOptions Options { get; }

    /// <summary>The file's own project; null when none is known.</summary>
    public ProjectContext Project { get; }

    /// <summary>The model the file's analysis already has.</summary>
    public SemanticModel Model { get; }
}