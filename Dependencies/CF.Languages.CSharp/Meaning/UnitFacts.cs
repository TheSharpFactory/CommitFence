using System;
using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The facts of one project and framework, or of one fragment of code: what the meaning analyzer wrote about it.
/// </summary>
internal sealed class UnitFacts
{
    public IReadOnlyList<MeaningDeclaration> Declarations { get; init; }

    public IReadOnlyList<MeaningUse> Uses { get; init; }

    /// <summary>The switch statements compiled in this unit.</summary>
    public IReadOnlyList<SwitchFact> Switches { get; init; } = Array.Empty<SwitchFact>();

    /// <summary>What the compiler says of the null comparisons and the this accesses compiled in this unit.</summary>
    public IReadOnlyList<ConstructFact> Constructs { get; init; } = Array.Empty<ConstructFact>();

    /// <summary>The const field declarations compiled in this unit and whether each is needed as a constant.</summary>
    public IReadOnlyList<ConstFieldFact> ConstFields { get; init; } = Array.Empty<ConstFieldFact>();
}