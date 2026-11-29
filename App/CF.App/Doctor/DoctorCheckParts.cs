using System;
using System.Threading.Tasks;
using CF.App.Parts;
using CF.App.Review;
using CF.Core.Setup;

namespace CF.App.Doctor;

/// <summary>
/// What one Doctor check is made of: its result, how its actions are opened, the clipboard, how a line is added to a hook,
/// where it was added, and the step that commits the hook.
/// </summary>
internal sealed class DoctorCheckParts
{
    public DoctorCheckResult Result { get; init; }

    public Action<DoctorAction> Open { get; init; }

    public Func<ITextClipboard> Clipboard { get; init; }

    public Func<DoctorCheckViewModel, HookAddition, Task> AddHookLine { get; init; }

    public string HookAddedAt { get; init; }

    public SetupNextStep CommitHook { get; init; }
}