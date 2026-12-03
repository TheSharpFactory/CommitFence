using System;
using System.Text;

namespace CF.Core.Fixes;

/// <summary>
/// A file read as text, with the way its bytes were written: UTF-8 with or without a byte order mark, or UTF-16 with its
/// mark. The text is turned into bytes again in the same way, mark included.
/// </summary>
internal sealed class FileEncoding
{
    private readonly Encoding _encoding;
    private readonly bool _hasMark;

    private FileEncoding(Encoding encoding, bool hasMark, string text)
    {
        _encoding = encoding;
        _hasMark = hasMark;
        Text = text;
    }

    /// <summary>The text of the file, without its byte order mark.</summary>
    public string Text { get; }

    /// <summary>
    /// Reads the bytes of a file. The UTF-32 marks are looked for first, because a UTF-32 little-endian mark starts like a
    /// UTF-16 one.
    /// </summary>
    /// <param name="bytes">The bytes of the file.</param>
    /// <returns>The file as text; null when it is UTF-32, or when a byte is not valid in its encoding.</returns>
    public static FileEncoding TryRead(ReadOnlySpan<byte> bytes)
    {
        if(bytes.StartsWith(new byte[] { 0xFF, 0xFE, 0x00, 0x00 }) || bytes.StartsWith(new byte[] { 0x00, 0x00, 0xFE, 0xFF }))
            return null;

        if(bytes.StartsWith(new byte[] { 0xFF, 0xFE }))
            return Decode(new UnicodeEncoding(false, true, true), true, bytes);

        if(bytes.StartsWith(new byte[] { 0xFE, 0xFF }))
            return Decode(new UnicodeEncoding(true, true, true), true, bytes);

        if(bytes.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }))
            return Decode(new UTF8Encoding(true, true), true, bytes);

        return Decode(new UTF8Encoding(false, true), false, bytes);
    }

    /// <summary>
    /// The bytes of a text, written the way the file was.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The mark, when the file had one, and the text in the encoding of the file.</returns>
    public byte[] Encode(string text)
    {
        var content = _encoding.GetBytes(text);

        if(!_hasMark)
            return content;

        var mark = _encoding.GetPreamble();
        var bytes = new byte[mark.Length + content.Length];

        mark.CopyTo(bytes, 0);
        content.CopyTo(bytes, mark.Length);

        return bytes;
    }

    private static FileEncoding Decode(Encoding encoding, bool hasMark, ReadOnlySpan<byte> bytes)
    {
        var markLength = hasMark ? encoding.GetPreamble().Length : 0;

        try
        {
            return new FileEncoding(encoding, hasMark, encoding.GetString(bytes.Slice(markLength)));
        }
        catch(DecoderFallbackException)
        {
            return null;
        }
    }
}