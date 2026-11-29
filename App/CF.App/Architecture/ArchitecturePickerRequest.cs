using System;
using System.Collections.Generic;
using Avalonia.Controls;
using CF.App.Rules.Page;

namespace CF.App.Architecture;

/// <summary>The anchor, entries, and selection action for an architecture picker.</summary>
internal sealed class ArchitecturePickerRequest
{
    public Button Button { get; init; }

    public string Title { get; init; }

    public IReadOnlyList<PickerEntryViewModel> Choices { get; init; }

    public bool Find { get; init; }

    public Action<string> Choose { get; init; }
}