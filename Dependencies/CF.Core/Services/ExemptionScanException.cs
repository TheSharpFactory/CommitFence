using System;

namespace CF.Core.Services;

/// <summary>The last commit cannot be scanned: the folder is not in a repository, or git cannot be asked.</summary>
public sealed class ExemptionScanException : Exception
{
    /// <summary>Creates the exception with the plain reason.</summary>
    /// <param name="message">The reason the commit could not be scanned.</param>
    public ExemptionScanException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with the plain reason and the failure behind it.</summary>
    /// <param name="message">The reason the commit could not be scanned.</param>
    /// <param name="innerException">The failure that prevented the scan.</param>
    public ExemptionScanException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}