using System;
using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The facts of one project and framework whose log was closed correctly: what the meaning analyzer wrote, as it wrote
/// it (kept so that the answers can be kept for later), and what it says.
/// </summary>
internal sealed class UnitFacts
{
    public UnitFacts(string partKey, IReadOnlyList<string> factLines, string closingLine, IReadOnlyList<MeaningDeclaration> declarations, IReadOnlyList<MeaningUse> uses)
    {
        PartKey = partKey;
        FactLines = factLines;
        ClosingLine = closingLine;
        Declarations = declarations;
        Uses = uses;
    }

    /// <summary>
    /// The project file relative to the tree, a bar, and the target framework.
    /// </summary>
    public string PartKey { get; }

    public IReadOnlyList<string> FactLines { get; }

    public string ClosingLine { get; }

    public IReadOnlyList<MeaningDeclaration> Declarations { get; }

    public IReadOnlyList<MeaningUse> Uses { get; }

    /// <summary>The switch statements compiled in this unit.</summary>
    public IReadOnlyList<SwitchFact> Switches { get; init; } = Array.Empty<SwitchFact>();

    /// <summary>What the compiler says of the null comparisons and the this accesses compiled in this unit.</summary>
    public IReadOnlyList<ConstructFact> Constructs { get; init; } = Array.Empty<ConstructFact>();

    /// <summary>The const field declarations compiled in this unit and whether each is needed as a constant.</summary>
    public IReadOnlyList<ConstFieldFact> ConstFields { get; init; } = Array.Empty<ConstFieldFact>();

    /// <summary>The warnings the compiler gave on the source files of this unit.</summary>
    public IReadOnlyList<CompilerWarningFact> CompilerWarnings { get; set; } = Array.Empty<CompilerWarningFact>();
}