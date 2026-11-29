using System.Collections.Generic;
using CF.Core.Ports;
using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>
/// What the diagram of one module is laid out from: the layers of the modules, the chosen module, the allowed directions, the
/// breach to draw, and the width the diagram has.
/// </summary>
internal sealed class DiagramLayoutParts
{
    /// <summary>The rows of modules, the top first.</summary>
    public ModuleLayers Layers { get; init; }

    /// <summary>The module whose lines are drawn.</summary>
    public string Chosen { get; init; }

    /// <summary>Every allowed direction.</summary>
    public IReadOnlyList<StructureDirection> Directions { get; init; }

    /// <summary>The use that breaks a direction; its line is drawn when the chosen module is one of its ends.</summary>
    public StructureBreach Breach { get; init; }

    /// <summary>The width of the panel the diagram stands in.</summary>
    public double Viewport { get; init; }
}