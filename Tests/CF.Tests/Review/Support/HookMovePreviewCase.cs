namespace CF.Tests.Review.Support;

/// <summary>
/// One hook line reorder preview case for <see cref="DoctorHookTests"/>.
/// </summary>
internal sealed class HookMovePreviewCase : INamedCase
{
    public string Name { get; init; }

    public string Script { get; init; }

    public string Earlier { get; init; }

    public bool CanMove { get; init; }
}