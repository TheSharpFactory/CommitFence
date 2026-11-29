using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Review;
using CF.Core.Rules.Settings;

namespace CF.Composition;

/// <summary>
/// Inputs required to construct the change-set review coordinator in <see cref="CompositionRoot"/>.
/// </summary>
internal sealed class ChangeSetReviewRequest
{
    public CompositionParts Parts { get; init; }

    public IReadOnlyList<ILanguage> Languages { get; init; }

    public SettingsFile SettingsFile { get; init; }

    public SettingsInTree Settings { get; init; }

    public FileReviewer FileReviewer { get; init; }
}