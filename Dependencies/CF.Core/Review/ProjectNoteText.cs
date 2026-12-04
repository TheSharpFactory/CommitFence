using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// The notes of a project as a person reads them, in a review, a trial of a rule and a fix alike: the file, a colon and the
/// sentence.
/// </summary>
internal static class ProjectNoteText
{
    /// <summary>
    /// Each note once, as a person reads it.
    /// </summary>
    /// <param name="notes">The notes.</param>
    /// <param name="folder">The full path of the folder a file under it is named from, by its path with forward slashes; null to name every file in full.</param>
    /// <returns>The lines, in the order of the notes.</returns>
    public static List<string> Of(IReadOnlyList<ProjectNote> notes, string folder)
    {
        var lines = new List<string>(notes.Count);

        foreach(var note in notes)
        {
            var line = ShownFile(note.File, folder) + ": " + note.Sentence;

            if(!lines.Contains(line))
                lines.Add(line);
        }

        return lines;
    }

    private static string ShownFile(string file, string folder)
    {
        if(folder == null)
            return file;

        var relative = Path.GetRelativePath(folder, file);

        if(relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative))
            return file;

        return relative.Replace('\\', '/');
    }
}