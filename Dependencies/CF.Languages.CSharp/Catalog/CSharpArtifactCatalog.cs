using System.Collections.Generic;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using CF.Languages.CSharp.Catalog.Types;

namespace CF.Languages.CSharp.Catalog;

/// <summary>
/// The C# artifact types and their properties, each with its definition. Each type is made in its own file in the Types
/// folder; this class only lists them.
/// </summary>
internal sealed class CSharpArtifactCatalog : IArtifactCatalog
{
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

    public IReadOnlyList<ArtifactType> ArtifactTypes { get; }

    public ArtifactType FindArtifactType(string name)
    {
        foreach(var artifactType in ArtifactTypes)
        {
            if(string.CompareOrdinal(artifactType.Name, name) == 0)
                return artifactType;
        }

        return null;
    }
}