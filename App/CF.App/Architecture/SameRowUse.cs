using CF.Core.Services;

namespace CF.App.Architecture;

// A line between the chosen module and another module of its row: an allowed direction, or the use that breaks one.
// Side is -1 for a module on the left, 1 on the right; Distance counts the places between them, one for neighbours.
internal sealed record SameRowUse(StructureDirection Direction, DiagramLineKind Kind, string Partner, int Side, int Distance);