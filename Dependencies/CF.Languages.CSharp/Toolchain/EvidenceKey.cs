using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CF.Core.Ports;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// The key of what a compile read: the text that tells whether a compile kept earlier would give the same answer today.
/// </summary>
/// <remarks>
/// It is made of the target framework, the compiler (the SDK version), the version of the meaning analyzer, the tree, the
/// settings of ours, and the manifest the build wrote after the compile (see <see cref="ToolchainTargets" />): every
/// property line, and for every file the compiler was given, its path and the hash of its content, in the order the
/// compiler is given them. Nothing is guessed from the project. A file that is missing or cannot be read, no manifest, a
/// manifest that does not end with its closing line or lists no source, a manifest that says the compiler's log was not
/// the one asked for, or one that marks that no key can be made gives no key, and with no key nothing kept is used or written. A file outside the tree (the SDK, the
/// packages) is hashed once for the review, a file inside it every time.
/// </remarks>
internal sealed class EvidenceKey
{
    private static string AskedLogLine { get; } = "errorlog|True";
    private static string EndLine { get; } = "end|manifest";
    private static string NoKeyTag { get; } = "nokey";
    private static string EndTag { get; } = "end";
    private static string SourceTag { get; } = "source";
    private static string PropertyTag { get; } = "prop";
    private static string LogTag { get; } = "errorlog";

    private readonly IFileSystem _fileSystem;
    private readonly string _treeFolder;
    private readonly string _compilerVersion;
    private readonly string _analyzerHash;
    private readonly Dictionary<string, string> _hashesOutsideTree = new Dictionary<string, string>(ToolchainPaths.Comparer);

    public EvidenceKey(IFileSystem fileSystem, string treeFolder, string compilerVersion, string analyzerHash)
    {
        _fileSystem = fileSystem;
        _treeFolder = ToolchainPaths.Normalize(treeFolder);
        _compilerVersion = compilerVersion;
        _analyzerHash = analyzerHash;
    }

    /// <summary>
    /// The key for the unit from the manifest its build wrote, or nothing when it cannot be made.
    /// </summary>
    public string Create(ProjectUnit unit, string manifestPath)
    {
        try
        {
            if(!_fileSystem.FileExists(manifestPath))
                return null;

            var manifest = ReadManifestLines(_fileSystem.ReadAllText(manifestPath));

            if(!IsWhole(manifest))
                return null;

            var lines = new List<string> { "framework=" + unit.Framework, "compiler=" + _compilerVersion, "analyzer=" + _analyzerHash, "tree=" + _treeFolder, "settings=" + BuildSettings.Fingerprint() };

            foreach(var entry in manifest)
            {
                lines.Add(DescribeLine(entry));
            }

            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", lines)))).ToLowerInvariant();
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static List<string> ReadManifestLines(string text)
    {
        var lines = new List<string>();
        var remaining = text.AsSpan();

        while(remaining.Length > 0)
        {
            var end = remaining.IndexOf('\n');
            var line = end < 0 ? remaining : remaining.Slice(0, end);

            remaining = end < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(end + 1);

            var trimmed = line.TrimEnd('\r');

            if(trimmed.Length > 0)
                lines.Add(trimmed.ToString());
        }

        return lines;
    }

    private static bool IsWhole(List<string> manifest)
    {
        if(manifest.Count == 0)
            return false;

        if(string.CompareOrdinal(manifest[manifest.Count - 1], EndLine) != 0)
            return false;

        var logLineCount = 0;
        var hasAskedLog = false;
        var hasSource = false;
        var logPrefix = LogTag + "|";
        var sourcePrefix = SourceTag + "|";
        var noKeyPrefix = NoKeyTag + "|";

        foreach(var line in manifest)
        {
            if(line.StartsWith(noKeyPrefix, StringComparison.Ordinal))
                return false;

            if(line.StartsWith(logPrefix, StringComparison.Ordinal))
                logLineCount++;

            if(string.CompareOrdinal(line, AskedLogLine) == 0)
                hasAskedLog = true;

            if(line.StartsWith(sourcePrefix, StringComparison.Ordinal))
                hasSource = true;
        }

        return logLineCount == 1 && hasAskedLog && hasSource;
    }

    private string DescribeLine(string line)
    {
        var span = line.AsSpan();
        var bar = span.IndexOf('|');

        if(bar < 0)
            return line;

        var tag = span.Slice(0, bar);

        if(tag.SequenceEqual(PropertyTag.AsSpan()) || tag.SequenceEqual(LogTag.AsSpan()) || tag.SequenceEqual(EndTag.AsSpan()))
            return line;

        var path = ToolchainPaths.Normalize(span.Slice(bar + 1).ToString());

        return $"{tag}|{ToolchainPaths.RelativeTo(_treeFolder, path)}|{HashOf(path)}";
    }

    private string HashOf(string path)
    {
        if(ToolchainPaths.IsUnder(_treeFolder, path))
            return HashFile(path);

        if(!_hashesOutsideTree.TryGetValue(path, out var hash))
        {
            hash = HashFile(path);
            _hashesOutsideTree[path] = hash;
        }

        return hash;
    }

    private string HashFile(string path)
    {
        using(var stream = _fileSystem.OpenRead(path))
        {
            return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        }
    }
}