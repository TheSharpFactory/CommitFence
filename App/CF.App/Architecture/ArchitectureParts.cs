using System;
using CF.App.Rules;
using CF.Core.Ports;
using CF.Core.Services;

namespace CF.App.Architecture;

/// <summary>
/// What the Architecture screen is made of: the structure service, the clock, the folder that is open, the changes of the
/// settings file, and how it asks the Review screen about a judgment it holds and opens it.
/// </summary>
internal sealed class ArchitectureParts
{
    public IStructureService Service { get; init; }

    public IClock Clock { get; init; }

    public OpenedFolder Folder { get; init; }

    public ISettingsChangeSource Changes { get; init; }

    public Func<StructureJudgment, bool> HoldsReview { get; init; }

    public Action<StructureJudgment> OpenReview { get; init; }
}