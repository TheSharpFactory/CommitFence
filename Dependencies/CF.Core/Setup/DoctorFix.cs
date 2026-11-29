using System.Collections.Generic;

namespace CF.Core.Setup;

/// <summary>What a person can do about a failed check.</summary>
public sealed record DoctorFix
{
    /// <summary>
    /// Creates the fix.
    /// </summary>
    /// <param name="text">The instructions to show.</param>
    /// <param name="actions">Optional actions to offer, in order.</param>
    /// <param name="excerpt">The related file and lines, when available.</param>
    /// <param name="afterMove">The same excerpt with the hook line moved, when available.</param>
    public DoctorFix(DoctorText text, IReadOnlyList<DoctorAction> actions, DoctorExcerpt excerpt = null, DoctorExcerpt afterMove = null)
    {
        Text = text;
        Actions = actions;
        Excerpt = excerpt;
        AfterMove = afterMove;
    }

    /// <summary>The label for the original excerpt when a preview follows it.</summary>
    public static string NowHeading { get; } = "Now";

    /// <summary>The label for the preview of the moved hook line.</summary>
    public static string AfterMoveHeading { get; } = "After the move";

    /// <summary>The label for the preview of an inserted hook line.</summary>
    public static string AfterAddingHeading { get; } = "After adding";

    /// <summary>The instructions to show.</summary>
    public DoctorText Text { get; }

    /// <summary>Optional actions to offer, in order.</summary>
    public IReadOnlyList<DoctorAction> Actions { get; }

    /// <summary>The related file and lines, when available.</summary>
    public DoctorExcerpt Excerpt { get; }

    /// <summary>The same excerpt with the hook line moved, when available.</summary>
    public DoctorExcerpt AfterMove { get; }

    /// <summary>The insertion offered by Doctor, when the script can be edited safely.</summary>
    public HookAddition Addition { get; init; }

    /// <summary>The caption for configuration to copy, when offered.</summary>
    public DoctorText EntryHeading { get; init; }

    /// <summary>How to merge the entry into an existing configuration.</summary>
    public DoctorText EntryHint { get; init; }
}