using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;

namespace CF.Composition;

/// <summary>
/// Inputs required to construct the review service in <see cref="CompositionRoot"/>.
/// </summary>
internal sealed class ReviewServiceRequest
{
    public CompositionParts Parts { get; init; }

    public IReadOnlyList<ILanguage> Languages { get; init; }

    public IReadOnlyList<ICodeAnalysis> Analyses { get; init; }

    public SettingsFile SettingsFile { get; init; }

    public IReviewHistory History { get; init; }

    public IWorkingStatus Status { get; init; }

    // discovers the unstaged changes for the review of them, which judges the working folder against the active index
    public IUnstagedChanges UnstagedChanges { get; init; }
}