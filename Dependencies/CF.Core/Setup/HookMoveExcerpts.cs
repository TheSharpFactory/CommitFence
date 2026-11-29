namespace CF.Core.Setup;

/// <summary>
/// The opening of a hook as it is now and as it reads with its review command moved up; the second
/// is null when the command cannot be moved.
/// </summary>
internal sealed class HookMoveExcerpts
{
    public HookMoveExcerpts(DoctorExcerpt now, DoctorExcerpt afterMove)
    {
        Now = now;
        AfterMove = afterMove;
    }

    public DoctorExcerpt Now { get; }

    public DoctorExcerpt AfterMove { get; }
}