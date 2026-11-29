using System;
using System.IO;
using System.Security;
using CF.Core.Ports;

namespace CF.Core.Setup;

/// <summary>Shared result construction and handling of machine failures.</summary>
public abstract class DoctorCheck : IDoctorCheck
{
    /// <summary>Creates a check with its display information.</summary>
    /// <param name="group">The heading above the check.</param>
    /// <param name="title">The check's title.</param>
    /// <param name="needsGit">Why the check needs Git.</param>
    protected DoctorCheck(string group, string title, string needsGit)
    {
        Group = group;
        Title = title;
        NeedsGit = needsGit;
    }

    /// <inheritdoc />
    public string Group { get; }

    /// <inheritdoc />
    public string Title { get; }

    /// <inheritdoc />
    public string NeedsGit { get; }

    /// <inheritdoc />
    public DoctorCheckResult Run(DoctorContext context)
    {
        try
        {
            return Check(context);
        }
        catch(Exception exception) when(IsMachineFailure(exception))
        {
            return Fail(new DoctorText("The check could not finish: ", Message(exception)), new DoctorText("Correct the problem shown above, then check again."));
        }
    }

    /// <summary>Runs the check with the repository facts available.</summary>
    /// <param name="context">The repository and the machine the check looks at.</param>
    /// <returns>The result of the check.</returns>
    protected abstract DoctorCheckResult Check(DoctorContext context);

    /// <summary>Builds a passing result.</summary>
    /// <param name="found">What the check found.</param>
    /// <param name="sdkVersion">The version of the toolchain the check used, when it used one.</param>
    /// <returns>A result that passes.</returns>
    protected DoctorCheckResult Pass(DoctorText found, string sdkVersion = null)
    {
        return new DoctorCheckResult(Group, Title) { Outcome = DoctorOutcome.Passes, Found = found, SdkVersion = sdkVersion };
    }

    /// <summary>Builds a failing result with its fix.</summary>
    /// <param name="found">What the check found.</param>
    /// <param name="fix">What a person can do about it.</param>
    /// <param name="impact">What the failure does to the review.</param>
    /// <returns>A result that fails.</returns>
    protected DoctorCheckResult Fail(DoctorText found, DoctorText fix, DoctorImpact impact = DoctorImpact.Review)
    {
        return Fail(found, new DoctorFix(fix, Array.Empty<DoctorAction>()), impact);
    }

    /// <summary>Builds a failing result with a fix that offers actions or shows lines of a file.</summary>
    /// <param name="found">What the check found.</param>
    /// <param name="fix">What a person can do about it, with its actions and lines.</param>
    /// <param name="impact">What the failure does to the review.</param>
    /// <param name="sdkVersion">The version of the toolchain the check used, when it used one.</param>
    /// <returns>A result that fails.</returns>
    protected DoctorCheckResult Fail(DoctorText found, DoctorFix fix, DoctorImpact impact, string sdkVersion = null)
    {
        return new DoctorCheckResult(Group, Title)
        {
            Outcome = DoctorOutcome.Fails,
            Found = found,
            Fix = fix,
            Impact = impact,
            SdkVersion = sdkVersion
        };
    }

    /// <summary>Whether an exception is an expected machine or settings problem.</summary>
    /// <param name="exception">The exception a check threw.</param>
    /// <returns>True when the exception is a machine or settings problem.</returns>
    public static bool IsMachineFailure(Exception exception)
    {
        return exception is GitException || exception is IOException || exception is UnauthorizedAccessException
            || exception is SecurityException || exception is ArgumentException
            || exception is NotSupportedException || exception is TimeoutException;
    }

    /// <summary>The error on one line.</summary>
    /// <param name="exception">The exception to describe.</param>
    /// <returns>The message of the exception, on one line.</returns>
    public static string Message(Exception exception)
    {
        return exception.Message.ReplaceLineEndings(" ").Trim();
    }
}