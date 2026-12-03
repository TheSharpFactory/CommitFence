using System.Text;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Builds the text a test expects from the writer, with the line ending the writer uses on every operating system.
/// </summary>
public static class ExpectedText
{
    /// <summary>
    /// The line ending of the writer: CRLF, whatever the operating system.
    /// </summary>
    public static string NewLine { get; } = "\r\n";

    /// <summary>
    /// The lines one after the other, each ended by the writer's line ending.
    /// </summary>
    /// <param name="lines">The lines, without their line endings.</param>
    /// <returns>The text with every line ended by CRLF.</returns>
    public static string Lines(params string[] lines)
    {
        var text = new StringBuilder();

        for(var i = 0; i < lines.Length; i++)
        {
            text.Append(lines[i]);
            text.Append(NewLine);
        }

        return text.ToString();
    }
}