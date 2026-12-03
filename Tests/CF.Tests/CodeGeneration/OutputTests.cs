using System;
using System.IO;
using System.Text;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins what the writer gives when the file is taken out without a string (Output.cs): to a writer, to a stream and to a
/// file, in each encoding. The tests that save a file do it in a temporary folder of their own that is removed afterwards.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class OutputTests
{
    /// <summary>
    /// The letter e with an acute accent (U+00E9): one char in UTF-16, two bytes in UTF-8, one in Latin-1.
    /// </summary>
    private static string Accent { get; } = char.ConvertFromUtf32(0xE9);

    /// <summary>
    /// Writing to a text writer gives the same text as the string.
    /// </summary>
    [Fact]
    public void WritingToATextWriterGivesTheSameTextAsTheString()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenClass("public", "Sink");
        CSharpFile.Line("pour()");
        CSharpFile.CloseType();

        using(var writer = new StringWriter())
        {
            CSharpFile.WriteTo(writer);

            Assert.Equal(CSharpFile.ToString(), writer.ToString());
            Assert.Equal(ExpectedText.Lines("public class Sink", "{", "    pour();", "}"), writer.ToString());
        }
    }

    /// <summary>
    /// Writing to a stream gives UTF-8 without a byte order mark.
    /// </summary>
    [Fact]
    public void WritingToAStreamGivesUtf8WithoutAByteOrderMark()
    {
        CSharpFile.Start(4);
        CSharpFile.Line(Accent);

        using(var stream = new MemoryStream())
        {
            CSharpFile.WriteTo(stream);

            AssertAccentLine(stream.ToArray(), 0);
        }
    }

    /// <summary>
    /// Writing to a stream in another encoding writes that encoding's byte order mark first, when it has one.
    /// </summary>
    [Fact]
    public void WritingToAStreamInAnotherEncodingWritesItsByteOrderMarkFirst()
    {
        CSharpFile.Start(4);
        CSharpFile.Line(Accent);

        using(var withMark = new MemoryStream())
        {
            CSharpFile.WriteTo(withMark, new UTF8Encoding(true));

            AssertAccentLine(withMark.ToArray(), 3);
        }

        using(var utf16 = new MemoryStream())
        {
            CSharpFile.WriteTo(utf16, Encoding.Unicode);

            Assert.Equal(new byte[] { 0xFF, 0xFE, 0xE9, 0x00, 0x3B, 0x00, 0x0D, 0x00, 0x0A, 0x00 }, utf16.ToArray());
        }

        using(var latin = new MemoryStream())
        {
            CSharpFile.WriteTo(latin, Encoding.Latin1);

            Assert.Equal(new byte[] { 0xE9, 0x3B, 0x0D, 0x0A }, latin.ToArray());
        }
    }

    /// <summary>
    /// Saving writes the file as UTF-8 without a byte order mark and replaces a longer file that is there.
    /// </summary>
    [Fact]
    public void SavingWritesUtf8WithoutAByteOrderMarkAndReplacesAFileThatIsThere()
    {
        using(var folder = new TestFolder())
        {
            var path = Path.Combine(folder.Path, "saved.cs");

            CSharpFile.Start(4);
            CSharpFile.Line("a long first statement that is saved first");
            CSharpFile.Save(path);

            CSharpFile.Start(4);
            CSharpFile.Line(Accent);
            CSharpFile.Save(path);

            AssertAccentLine(File.ReadAllBytes(path), 0);
        }
    }

    /// <summary>
    /// Saving in an encoding with a byte order mark writes the mark first.
    /// </summary>
    [Fact]
    public void SavingInAnEncodingWithAByteOrderMarkWritesTheMarkFirst()
    {
        using(var folder = new TestFolder())
        {
            var path = Path.Combine(folder.Path, "marked.cs");

            CSharpFile.Start(4);
            CSharpFile.Line(Accent);
            CSharpFile.Save(path, new UTF8Encoding(true));

            AssertAccentLine(File.ReadAllBytes(path), 3);
        }
    }

    /// <summary>
    /// A missing writer, stream, encoding or path is refused, and the exception names the argument.
    /// </summary>
    [Fact]
    public void AMissingWriterStreamEncodingOrPathIsRefusedByName()
    {
        CSharpFile.Start(4);
        CSharpFile.Line("kept()");

        Assert.Equal("writer", NameOfRefusedWriter());
        Assert.Equal("stream", NameOfRefusedStream());
        Assert.Equal("stream", NameOfRefusedStreamWithEncoding());
        Assert.Equal("encoding", NameOfRefusedEncodingOfAStream());
        Assert.Equal("path", NameOfRefusedPath());
        Assert.Equal("encoding", NameOfRefusedEncodingOfAFile());
        Assert.Equal(ExpectedText.Lines("kept();"), CSharpFile.ToString());
    }

    /// <summary>
    /// The bytes of the line the tests write: an optional byte order mark of the given length (0 or 3 bytes), then e with an
    /// acute accent in UTF-8 (C3 A9), a semicolon and CRLF.
    /// </summary>
    private static void AssertAccentLine(byte[] actual, int markLength)
    {
        Assert.Equal(markLength + 5, actual.Length);

        if(markLength == 3)
        {
            Assert.Equal(0xEF, actual[0]);
            Assert.Equal(0xBB, actual[1]);
            Assert.Equal(0xBF, actual[2]);
        }

        Assert.Equal(0xC3, actual[markLength]);
        Assert.Equal(0xA9, actual[markLength + 1]);
        Assert.Equal(0x3B, actual[markLength + 2]);
        Assert.Equal(0x0D, actual[markLength + 3]);
        Assert.Equal(0x0A, actual[markLength + 4]);
    }

    private static string NameOfRefusedWriter()
    {
        try
        {
            CSharpFile.WriteTo((TextWriter)null);
        }
        catch(ArgumentNullException ex)
        {
            return ex.ParamName;
        }

        return null;
    }

    private static string NameOfRefusedStream()
    {
        try
        {
            CSharpFile.WriteTo((Stream)null);
        }
        catch(ArgumentNullException ex)
        {
            return ex.ParamName;
        }

        return null;
    }

    private static string NameOfRefusedStreamWithEncoding()
    {
        try
        {
            CSharpFile.WriteTo(null, Encoding.ASCII);
        }
        catch(ArgumentNullException ex)
        {
            return ex.ParamName;
        }

        return null;
    }

    private static string NameOfRefusedEncodingOfAStream()
    {
        try
        {
            using(var stream = new MemoryStream())
            {
                CSharpFile.WriteTo(stream, null);
            }
        }
        catch(ArgumentNullException ex)
        {
            return ex.ParamName;
        }

        return null;
    }

    private static string NameOfRefusedPath()
    {
        try
        {
            CSharpFile.Save(null);
        }
        catch(ArgumentNullException ex)
        {
            return ex.ParamName;
        }

        return null;
    }

    private static string NameOfRefusedEncodingOfAFile()
    {
        try
        {
            CSharpFile.Save("never-written.cs", null);
        }
        catch(ArgumentNullException ex)
        {
            return ex.ParamName;
        }

        return null;
    }
}