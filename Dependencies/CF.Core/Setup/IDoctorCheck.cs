namespace CF.Core.Setup;

/// <summary>One read-only diagnosis for Doctor.</summary>
public interface IDoctorCheck
{
    /// <summary>The heading above the check.</summary>
    string Group { get; }

    /// <summary>The check's title.</summary>
    string Title { get; }

    /// <summary>Why the check needs Git.</summary>
    string NeedsGit { get; }

    /// <summary>Runs the check once.</summary>
    /// <param name="context">The repository and the machine the check looks at.</param>
    /// <returns>The result of the check.</returns>
    DoctorCheckResult Run(DoctorContext context);
}