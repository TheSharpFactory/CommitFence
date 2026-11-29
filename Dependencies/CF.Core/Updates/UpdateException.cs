using System;

namespace CF.Core.Updates;

/// <summary>
/// An update step that failed, with a message for the user.
/// </summary>
public sealed class UpdateException : Exception
{
    /// <summary>
    /// Creates the exception with the message the user is shown.
    /// </summary>
    /// <param name="message">The message the user is shown.</param>
    public UpdateException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Creates the exception with the message the user is shown and the failure behind it.
    /// </summary>
    /// <param name="message">The message the user is shown.</param>
    /// <param name="innerException">The failure behind the message.</param>
    public UpdateException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}