using System;
using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Reader;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Analysis.Catalog;

/// <summary>
/// The C# artifact types and their properties, each with its definition. Each type is made in its own file in the Types
/// folder; this class lists them, and says which files can hold each one and which rules code judged on its own cannot answer.
/// </summary>
public sealed class CSharpArtifactCatalog : IArtifactCatalog
{
    private static string CompilerWarningsReason { get; } = "the rule judges the compiler's warnings, which CommitFence does not report";

    private static string ProjectFilesReason { get; } = "the rule is for a project or a solution file, and this is C# code";

    private static string ConstantReason { get; } = "the rule judges whether a const field is needed as a constant, which depends on the other files of the project and not on this code alone";

    /// <summary>
    /// Creates the catalog with every C# artifact type.
    /// </summary>
    public CSharpArtifactCatalog()
    {
        ArtifactTypes = new List<ArtifactType>
        {
            IfStatementType.Create(),
            MethodType.Create(),
            ClassType.Create(),
            UsageType.Create(),
            FileType.Create(),
            ConstructType.Create(),
            LoopType.Create(),
            FieldType.Create(),
            ConstructorType.Create(),
            SwitchStatementType.Create(),
            ProjectType.Create(),
            SolutionType.Create(),
            StatementType.Create(),
            PropertyType.Create(),
            CompilerWarningType.Create()
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<ArtifactType> ArtifactTypes { get; }

    /// <inheritdoc />
    public ArtifactType FindArtifactType(string name)
    {
        foreach(var artifactType in ArtifactTypes)
        {
            if(string.CompareOrdinal(artifactType.Name, name) == 0)
                return artifactType;
        }

        return null;
    }

    /// <summary>
    /// Whether the file at this path can hold artifacts of the given type, judged by the ending of its name alone.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <param name="artifactType">The artifact type name from the catalog.</param>
    /// <returns><c>true</c> when the file can hold artifacts of that type; otherwise, or for any other file, <c>false</c>.</returns>
    public static bool CanHoldArtifact(string path, string artifactType)
    {
        if(ProjectFileReader.IsProjectFile(path))
            return string.CompareOrdinal(artifactType, ProjectType.Name) == 0;

        if(ProjectFileReader.IsSolutionFile(path))
            return string.CompareOrdinal(artifactType, SolutionType.Name) == 0;

        if(path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            return IsCodeArtifact(artifactType);

        return false;
    }

    /// <summary>
    /// Why C# code judged on its own, with no build and no other file, cannot answer the rule.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <returns>Nothing when code judged on its own answers the rule; otherwise the reason, in plain words.</returns>
    public static string WhyNotJudgedAlone(RuleDefinition rule)
    {
        if(string.CompareOrdinal(rule.ArtifactType, CompilerWarningType.Name) == 0)
            return CompilerWarningsReason;

        if(string.CompareOrdinal(rule.ArtifactType, ProjectType.Name) == 0 || string.CompareOrdinal(rule.ArtifactType, SolutionType.Name) == 0)
            return ProjectFilesReason;

        if(AsksIfNeededAsConstant(rule.Where) || AsksIfNeededAsConstant(rule.Require))
            return ConstantReason;

        return null;
    }

    private static bool IsCodeArtifact(string artifactType)
    {
        return string.CompareOrdinal(artifactType, ProjectType.Name) != 0
            && string.CompareOrdinal(artifactType, SolutionType.Name) != 0;
    }

    private static bool AsksIfNeededAsConstant(IReadOnlyList<RuleCondition> conditions)
    {
        foreach(var condition in conditions)
        {
            if(string.CompareOrdinal(condition.PropertyName, FieldType.NeededAsConstant) == 0)
                return true;
        }

        return false;
    }
}