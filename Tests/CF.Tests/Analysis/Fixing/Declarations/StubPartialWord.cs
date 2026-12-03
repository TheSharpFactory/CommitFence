using System.Collections.Generic;
using CF.Analysis.Fixing;
using CF.Analysis.Fixing.Declarations;
using CF.CodeGeneration;
using CF.Core.Code;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// A word made up for the test, to show that a new word needs a small class of its own and nothing of the mechanism: it says
/// whether a class is partial, and stands for the keyword partial. One that also makes the class static changes more than it
/// says.
/// </summary>
internal sealed class StubPartialWord : IDeclarationWord
{
    private readonly bool _alsoMakesStatic;

    public StubPartialWord(bool alsoMakesStatic)
    {
        _alsoMakesStatic = alsoMakesStatic;
    }

    /// <inheritdoc />
    public string Property
    {
        get
        {
            return "isPartial";
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<PropertyValue> Values
    {
        get
        {
            return new List<PropertyValue> { PropertyValue.FromBoolean(true), PropertyValue.FromBoolean(false) };
        }
    }

    /// <inheritdoc />
    public bool AppliesTo(ArtifactKind kind)
    {
        return kind == ArtifactKind.Class;
    }

    /// <inheritdoc />
    public IReadOnlyList<ReachableValue> ValuesAt(DeclarationSite site)
    {
        return new List<ReachableValue> { new ReachableValue(PropertyValue.FromBoolean(!site.Model.IsPartial), true) };
    }

    /// <inheritdoc />
    public void Set(DeclarationBase declaration, PropertyValue value)
    {
        declaration.IsPartial = value.Flag;

        if(_alsoMakesStatic)
            ((ComplexDeclarationBase)declaration).IsStatic = true;
    }

    /// <inheritdoc />
    public bool StandsFor(string keyword)
    {
        return string.CompareOrdinal(keyword, "partial") == 0;
    }

    /// <inheritdoc />
    public string EffectOf(DeclarationSite site, PropertyValue value)
    {
        return null;
    }
}