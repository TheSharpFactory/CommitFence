using System;

namespace CF.Analysis;

/// <summary>
/// The .NET SDK was not found on this machine, so there is nothing to read the code against.
/// </summary>
/// <remarks>
/// It is an <see cref="InvalidOperationException" />: a caller that does not tell the two apart still sees the same error.
/// </remarks>
public sealed class SdkNotFoundException : InvalidOperationException
{
    private static string Text { get; } = "the .NET SDK was not found on this machine";

    /// <summary>
    /// Creates the exception with its message.
    /// </summary>
    public SdkNotFoundException() : base(Text)
    {
    }
}