using System;

namespace CF.Core.Review;

/// <summary>
/// The address of a remote as a report may name it: where the code is hosted, never who signed in to it and never a folder
/// of the machine that reviewed.
/// </summary>
public static class RemoteAddress
{
    private static readonly string[] _hostedSchemes = new string[] { "https", "http", "ssh", "git" };

    /// <summary>
    /// The address without credentials, query or fragment, in the form scheme://host/path; the form user@host:path becomes
    /// ssh://host/path. Empty when the address is a path of a machine, which says nothing to anyone else, or cannot be read.
    /// </summary>
    /// <param name="address">The remote address as supplied by git.</param>
    /// <returns>The address safe to display, or an empty string for a local or unreadable address.</returns>
    public static string PublicOf(string address)
    {
        var text = address == null ? string.Empty : address.Trim();

        if(text.Length == 0)
            return string.Empty;

        if(Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            if(uri.IsFile)
                return string.Empty;

            if(uri.Host.Length > 0 && IsHostedScheme(uri.Scheme))
            {
                var port = uri.IsDefaultPort ? string.Empty : ":" + uri.Port;

                return $"{uri.Scheme}://{uri.Host}{port}{uri.AbsolutePath}";
            }
        }

        return PublicScpAddress(text.AsSpan());
    }

    private static bool IsHostedScheme(string scheme)
    {
        foreach(var hostedScheme in _hostedSchemes)
        {
            if(string.CompareOrdinal(scheme, hostedScheme) == 0)
                return true;
        }

        return false;
    }

    private static string PublicScpAddress(ReadOnlySpan<char> address)
    {
        var colon = address.IndexOf(':');

        if(colon < 2)
            return string.Empty;

        var authority = address.Slice(0, colon);
        var path = address.Slice(colon + 1);

        if(authority.IndexOfAny("/\\?#") >= 0 || path.StartsWith("//", StringComparison.Ordinal))
            return string.Empty;

        var userSeparator = authority.IndexOf('@');
        var host = authority.Slice(userSeparator + 1);

        // A one-character host would be ambiguous with a Windows drive.
        if(userSeparator == 0 || host.Length < 2 || host.Contains('@'))
            return string.Empty;

        foreach(var character in address)
        {
            if(char.IsWhiteSpace(character))
                return string.Empty;
        }

        if(path.IsEmpty)
            return string.Empty;

        // Git passes the scp path literally. Keep URI delimiters inside the path when reporting it as an SSH URL.
        var escaped = Uri.EscapeDataString(path.TrimStart('/'));
        var publicPath = escaped.Replace("%2F", "/", StringComparison.Ordinal).Replace("%40", "@", StringComparison.Ordinal);

        return $"ssh://{host}/{publicPath}";
    }
}