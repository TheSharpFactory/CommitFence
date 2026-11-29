using CF.Core.Changes;

namespace CF.Tests.Review.Support;

/// <summary>
/// The pushed ref and expected comparison range for one scenario in <see cref="PushRangeTests" />.
/// </summary>
internal sealed class PushRangeCase
{
    public PushRangeCase(PushedRef pushedRef, string tipName, string expectedBefore, bool expectedNote)
    {
        Ref = pushedRef;
        TipName = tipName;
        ExpectedBefore = expectedBefore;
        ExpectedNote = expectedNote;
    }

    public PushedRef Ref { get; }

    public string TipName { get; }

    public string ExpectedBefore { get; }

    public bool ExpectedNote { get; }
}