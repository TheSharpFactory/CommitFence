using System;
using System.Globalization;
using System.IO;
using CF.Core.Ports;
using static CF.Core.Setup.DoctorTextPart;

namespace CF.Core.Setup;

/// <summary>Checks the repository's private checkout without moving it.</summary>
internal sealed class PrivateCopyDoctorCheck : DoctorCheck
{
    private readonly ISnapshotInspector _snapshots;

    public PrivateCopyDoctorCheck(ISnapshotInspector snapshots)
        : base("This repository", "The private copy is in order", "locate the private copy")
    {
        _snapshots = snapshots;
    }

    protected override DoctorCheckResult Check(DoctorContext context)
    {
        var status = _snapshots.Inspect(context.Repository);
        var folder = CodeText(status.Folder);

        switch(status.State)
        {
            case PrivateCopyState.Absent:
                return Pass(new DoctorText("No private copy yet. The first full review creates it in ", folder, "."));
            case PrivateCopyState.InUse:
                return Fail(new DoctorText("A review is using the private copy in ", folder, "."),
                    new DoctorText("When that review finishes, check again."));
            case PrivateCopyState.IndexLocked:
                return IndexLocked(status.Folder);
            case PrivateCopyState.OutOfOrder:
                return Fail(new DoctorText("The private copy in ", folder, " and its index are incomplete or disagree."),
                    new DoctorText("Run a full review to let CommitFence restore the private copy, then check again."));
            case PrivateCopyState.InOrder:
                return Pass(new DoctorText("In ", folder, ", index last written at ", CodeText(IndexTime(status)), "."));
            default:
                throw new ArgumentOutOfRangeException(nameof(context));
        }
    }

    private static string IndexTime(PrivateCopyStatus status)
    {
        if(!status.IndexUpdatedAt.HasValue)
            return "an unknown time";

        return status.IndexUpdatedAt.Value.ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    private DoctorCheckResult IndexLocked(string folder)
    {
        var path = Path.Combine(folder, "index.lock");

        var fix = new DoctorText("Once no review is running, delete ", CodeText(path), ", then check again.");
        var actions = new DoctorAction[] { new DoctorAction(DoctorActionKind.CopyText, "Copy the lock file path", path) };

        return Fail(new DoctorText("The private copy's index is locked by a review that stopped."), new DoctorFix(fix, actions), DoctorImpact.Review);
    }
}