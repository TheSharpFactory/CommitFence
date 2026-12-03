using System;
using System.Collections.Generic;
using System.IO;

namespace CF.Core.Ports;

/// <summary>
/// Reading and writing files, behind a port so that Core touches no file itself.
/// </summary>
public interface IFileSystem
{
    /// <summary>
    /// Whether a file exists at this path.
    /// </summary>
    /// <param name="path">The file path to test.</param>
    /// <returns><c>true</c> if a file exists at <paramref name="path"/>; otherwise, <c>false</c>.</returns>
    bool FileExists(string path);

    /// <summary>Whether a folder exists at this path.</summary>
    /// <param name="path">The folder path to test.</param>
    /// <returns><c>true</c> if a directory exists at <paramref name="path"/>; otherwise, <c>false</c>.</returns>
    bool FolderExists(string path);

    /// <summary>Whether the file exists and the platform treats it as executable.</summary>
    /// <param name="path">The file path to inspect.</param>
    /// <returns><c>true</c> if the file exists and is executable; otherwise, <c>false</c>.</returns>
    bool IsExecutable(string path)
    {
        return FileExists(path);
    }

    /// <summary>
    /// The whole text of a file.
    /// </summary>
    /// <param name="path">The file path to read.</param>
    /// <returns>The full UTF-8 text contents of the file.</returns>
    string ReadAllText(string path);

    /// <summary>
    /// Opens a file for reading. The caller disposes the stream.
    /// </summary>
    /// <param name="path">The file path to open.</param>
    /// <returns>A readable stream positioned at the start of the file.</returns>
    Stream OpenRead(string path);

    /// <summary>
    /// Writes the text to a file, in UTF-8 without a byte order mark, replacing what was there. The folder must exist.
    /// </summary>
    /// <param name="path">The destination file path.</param>
    /// <param name="content">The text content to write.</param>
    void WriteAllText(string path, string content);

    /// <summary>
    /// Creates a file that must not exist yet and writes the text to it, in UTF-8 without a byte order mark.
    /// </summary>
    /// <remarks>
    /// An existing file is never touched: the call fails with an IOException. When writing fails after the file was
    /// created, the file is removed again.
    /// </remarks>
    /// <param name="path">The new file path to create.</param>
    /// <param name="content">The text content to write.</param>
    void WriteNewFile(string path, string content);

    /// <summary>Creates a new file with exactly these bytes, under the same rules as the text overload.</summary>
    /// <param name="path">The new file path to create.</param>
    /// <param name="content">The raw bytes to write.</param>
    void WriteNewFile(string path, ReadOnlySpan<byte> content)
    {
        throw new NotSupportedException();
    }

    /// <summary>Whether the file is marked read-only.</summary>
    /// <param name="path">The file path to inspect.</param>
    /// <returns><c>true</c> if the file has the read-only attribute; otherwise, <c>false</c>.</returns>
    bool IsReadOnly(string path)
    {
        return false;
    }

    /// <summary>Whether the path is a symbolic link or other reparse point.</summary>
    /// <param name="path">The file or folder path to inspect.</param>
    /// <returns><c>true</c> if the path is a symbolic link or reparse point; otherwise, <c>false</c>.</returns>
    bool IsLink(string path)
    {
        return false;
    }

    /// <summary>
    /// Whether each path below the folder passes through a symbolic link or a junction, and where it ends. Only the entries
    /// between the folder and each file, and the file itself, are looked at: the folder and everything above it never. A
    /// link is followed one step at a time, and only while its target lies inside the folder: of a target outside, nothing
    /// is read, not even whether it exists. What is learned is kept for this call only.
    /// </summary>
    /// <param name="folder">The folder the paths lie below.</param>
    /// <param name="paths">Paths relative to the folder, such as git gives them, or full paths below it. A path that does
    /// not lie below the folder is answered as passing through no link, and nothing of it is looked at.</param>
    /// <returns>One answer per path, in the order of the paths.</returns>
    IReadOnlyList<LinkedPath> FollowLinks(string folder, IReadOnlyList<string> paths)
    {
        var answers = new List<LinkedPath>(paths.Count);

        foreach(var path in paths)
        {
            answers.Add(LinkedPath.Plain(path));
        }

        return answers;
    }

    /// <summary>Writes an executable shell hook, checking the original contents and preserving its other mode bits.</summary>
    /// <param name="path">The hook file path to write.</param>
    /// <param name="original">The expected prior file contents, or <c>null</c> when creating a new hook.</param>
    /// <param name="content">The new hook bytes to write.</param>
    void WriteHook(string path, byte[] original, byte[] content)
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Moves the file to the destination, replacing the file that is there.
    /// </summary>
    /// <remarks>
    /// Both are on the same drive, so the replacement happens in one step: a reader sees the old file or the new one,
    /// never half of one.
    /// </remarks>
    /// <param name="source">The path of the existing file to move.</param>
    /// <param name="destination">The target path to replace.</param>
    void ReplaceFile(string source, string destination);

    /// <summary>
    /// Makes sure the folder exists, with the folders above it.
    /// </summary>
    /// <param name="path">The directory path to create if missing.</param>
    void CreateFolder(string path);

    /// <summary>
    /// Deletes the file; nothing happens when it does not exist.
    /// </summary>
    /// <param name="path">The file path to delete.</param>
    void DeleteFile(string path);

    /// <summary>
    /// Deletes the folder with everything in it; nothing happens when it does not exist.
    /// </summary>
    /// <param name="path">The directory path to delete.</param>
    void DeleteFolder(string path);

    /// <summary>
    /// The size of the file.
    /// </summary>
    /// <param name="path">The file path to measure.</param>
    /// <returns>The length of the file in bytes.</returns>
    long FileSize(string path);

    /// <summary>
    /// When the file was last written.
    /// </summary>
    /// <param name="path">The file path to inspect.</param>
    /// <returns>The time of the last write, in UTC.</returns>
    DateTime LastWriteTimeUtc(string path);

    /// <summary>
    /// The full paths of every file below the folder whose name ends with the extension (such as ".csproj"), found
    /// without entering the folders whose names are given, nor a folder below it that is a symbolic link or a junction, and
    /// without a file that is a symbolic link. The folder given is searched whether it is a link or not.
    /// </summary>
    /// <param name="folder">The root folder to search.</param>
    /// <param name="extension">The file extension suffix to match, such as <c>.csproj</c>.</param>
    /// <param name="skippedFolderNames">Directory names not to descend into during the search.</param>
    /// <returns>The full paths of all matching files found beneath <paramref name="folder"/>.</returns>
    IReadOnlyList<string> FindFiles(string folder, string extension, IReadOnlyList<string> skippedFolderNames);

    /// <summary>
    /// The full paths of the files that lie in the folder itself: the folders below it are not entered.
    /// </summary>
    /// <param name="folder">The folder to list.</param>
    /// <returns>The full path of each file in the folder, in ordinal order.</returns>
    /// <exception cref="IOException">The folder cannot be listed, for instance because it does not exist.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not list the folder.</exception>
    IReadOnlyList<string> ListFiles(string folder);

    /// <summary>
    /// The path with every symbolic link in it replaced by what it points to, so that the same folder has one name
    /// however it is reached. A part of the path that does not exist is left as it is.
    /// </summary>
    /// <remarks>
    /// A program started in a folder sees the folder under its real name, so the paths it writes into its logs use that
    /// name. A path of ours that goes through a link (on macOS the temporary folder, /var, is one) must be turned into
    /// the real one before it is compared with theirs.
    /// </remarks>
    /// <param name="path">The path whose symbolic links should be resolved.</param>
    /// <returns>The resolved path with existing symbolic link segments expanded.</returns>
    string ResolveRealPath(string path);
}