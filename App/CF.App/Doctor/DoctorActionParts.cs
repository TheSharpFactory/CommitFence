using System;
using CF.App.Review;
using CF.Core.Setup;

namespace CF.App.Doctor;

/// <summary>
/// What one action of a Doctor check is made of: the action, whether it is the main one, how it is opened, the clipboard, the
/// name of its copy button, and whether it is the quiet kind.
/// </summary>
internal sealed class DoctorActionParts
{
    public DoctorAction Action { get; init; }

    public bool IsPrimary { get; init; }

    public Action<DoctorAction> Open { get; init; }

    public Func<ITextClipboard> Clipboard { get; init; }

    public string CopyName { get; init; }

    public bool IsQuiet { get; init; }
}