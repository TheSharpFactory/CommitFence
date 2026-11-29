using System;

namespace CF.Core.Code;

/// <summary>
/// A source file cannot be read into artifacts, for example because it does not parse. The message is plain; the line
/// and the column, counted from 1, say where, when the problem has a place.
/// </summary>
public sealed class CodeReadException : Exception
{
    /// <summary>
    /// A problem at a line and a column of the file.
    /// </summary>
    /// <param name="message">The plain-language description of why reading failed.</param>
    /// <param name="line">The 1-based line number of the error, or <c>null</c> if not localized.</param>
    /// <param name="column">The 1-based column number of the error, or <c>null</c> if not localized.</param>
    public CodeReadException(string message, int? line, int? column)
        : base(message)
    {
        Line = line;
        Column = column;
    }

    /// <summary>
    /// The line, counted from 1, or nothing.
    /// </summary>
    public int? Line { get; }

    /// <summary>
    /// The column, counted from 1, or nothing.
    /// </summary>
    public int? Column { get; }
}