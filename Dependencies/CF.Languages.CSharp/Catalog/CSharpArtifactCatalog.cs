using System.Collections.Generic;
using System.Linq;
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
        var types = new List<ArtifactType>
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

        ArtifactTypes = types.OfType<ArtifactType>().ToList();
    }

    public IReadOnlyList<ArtifactType> ArtifactTypes { get; }

    public ArtifactType FindArtifactType(string name)
    {
        return ArtifactTypes.FirstOrDefault(artifactType => artifactType.Name == name);
    }
}