using System;
using System.Collections.Generic;

namespace CF.Core.Changes;

/// <summary>
/// Reads the lines git gives a pre-push hook: local ref, local object, remote ref and remote object, separated by
/// blanks.
/// </summary>
public static class PushedRefParser
{
    private static int ShortestObjectId { get; } = 40;

    /// <summary>
    /// Reads the whole standard input of the hook. Empty input gives no refs; a line that is cut off, has the wrong
    /// number of fields or holds something that is not an object id makes the input broken.
    /// </summary>
    /// <param name="text">The standard input of the hook, one ref line after another, each ended by a line feed.</param>
    /// <returns>The refs in the order git gave them, or the reason the input cannot be trusted.</returns>
    public static PushedRefs Parse(string text)
    {
        if(text.Length == 0)
            return PushedRefs.None;

        if(!text.EndsWith('\n'))
            return PushedRefs.Broken("the last ref line git gave the hook is cut off");

        var refs = new List<PushedRef>();
        var remaining = text.AsSpan();

        while(remaining.Length > 0)
        {
            var end = remaining.IndexOf('\n');
            var line = end < 0 ? remaining : remaining.Slice(0, end);

            remaining = end < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(end + 1);

            if(line.Length == 0)
                continue;

            var cleanLine = line.TrimEnd('\r');
            var pushedRef = ParseLine(cleanLine);

            if(pushedRef == null)
                return PushedRefs.Broken($"git gave the hook a ref line that cannot be read: '{cleanLine.ToString()}'");

            refs.Add(pushedRef);
        }

        return PushedRefs.FromRefs(refs);
    }

    private static PushedRef ParseLine(ReadOnlySpan<char> line)
    {
        var remaining = line;
        var localRef = TakeField(ref remaining);
        var localObject = TakeField(ref remaining);
        var remoteRef = TakeField(ref remaining);
        var remoteObject = TakeField(ref remaining);

        if(remoteObject.Length == 0 || TakeField(ref remaining).Length > 0)
            return null;

        if(!IsObjectId(localObject) || !IsObjectId(remoteObject))
            return null;

        return new PushedRef(localRef.ToString(), localObject.ToString(), remoteRef.ToString(), remoteObject.ToString());
    }

    /// <summary>
    /// Takes the next field off the front of what remains: the text up to the next blank, after any blanks in front of
    /// it. Empty when only blanks remain.
    /// </summary>
    private static ReadOnlySpan<char> TakeField(ref ReadOnlySpan<char> remaining)
    {
        remaining = remaining.TrimStart(' ');

        var end = remaining.IndexOf(' ');

        if(end < 0)
        {
            var last = remaining;

            remaining = ReadOnlySpan<char>.Empty;

            return last;
        }

        var field = remaining.Slice(0, end);

        remaining = remaining.Slice(end);

        return field;
    }

    private static bool IsObjectId(ReadOnlySpan<char> text)
    {
        if(text.Length < ShortestObjectId)
            return false;

        foreach(var character in text)
        {
            if(!Uri.IsHexDigit(character))
                return false;
        }

        return true;
    }
}