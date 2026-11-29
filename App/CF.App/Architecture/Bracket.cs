namespace CF.App.Architecture;

// Where a line over the row stands: its place among the lines of its side (the chosen module's port), among the lines
// that end at the same partner (the partner's port), and its height.
internal sealed record Bracket(SameRowUse Use, int Port, int PartnerPort);