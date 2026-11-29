using System.Collections.Generic;
using CF.Core.Code;
using CF.Languages.CSharp.Catalog.Types;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The meaning properties of a field: whether a const field is needed as a constant.
/// </summary>
/// <remarks>
/// A field that is not const is never needed as a constant. A const field that no build compiled has no answer and is
/// left out.
/// </remarks>
internal sealed partial class MeaningApplier
{
    private List<Property> FindFieldProperties(CodeFile file, Artifact artifact)
    {
        var isConst = artifact.FindProperty(FieldType.IsConst);

        if(isConst == null || !isConst.Value.Flag)
            return new List<Property> { Flag(FieldType.NeededAsConstant, false) };

        var needed = _index.FindNeededAsConstant(file.Path, artifact.Span);

        if(!needed.HasValue)
            return null;

        return new List<Property> { Flag(FieldType.NeededAsConstant, needed.Value) };
    }
}