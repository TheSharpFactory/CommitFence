using System;
using System.Collections.Generic;
using CF.Core.Rules;

namespace CF.Analysis.Build;

/// <summary>
/// The notes of the reading of a project, each once, in the order they were met.
/// </summary>
internal sealed class BuildNotes
{
    private readonly List<ProjectNote> _notes = new List<ProjectNote>();
    private readonly HashSet<string> _seen = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>The notes, in the order they were met.</summary>
    public IReadOnlyList<ProjectNote> All
    {
        get { return _notes; }
    }

    /// <summary>
    /// Adds a note, unless the same one was added.
    /// </summary>
    /// <param name="file">The full path of the file the note is about.</param>
    /// <param name="sentence">What could not be told and what was done instead.</param>
    public void Add(string file, string sentence)
    {
        if(_seen.Add(file + "\n" + sentence))
            _notes.Add(new ProjectNote(file, sentence));
    }

    /// <summary>
    /// Adds every note of a list, each unless the same one was added.
    /// </summary>
    /// <param name="notes">The notes.</param>
    public void AddAll(IReadOnlyList<ProjectNote> notes)
    {
        foreach(var note in notes)
        {
            Add(note.File, note.Sentence);
        }
    }

    /// <summary>
    /// Adds the note of something that cannot be told without building, naming where it became so when that is known.
    /// </summary>
    /// <param name="properties">The properties, which know where a property became one that cannot be told.</param>
    /// <param name="cause">The property that could not be told; null when something else could not.</param>
    /// <param name="subject">The file and what in it could not be decided.</param>
    /// <param name="outcome">What was done with the subject instead, such as is not added.</param>
    public void AddUndecided(BuildProperties properties, string cause, BuildOrigin subject, string outcome)
    {
        var origin = cause == null ? null : properties.OriginOf(cause);

        if(origin != null)
        {
            Add(origin.File, origin.What + " cannot be told without building, so " + subject.What + " " + outcome + ".");
        }
        else if(cause != null)
        {
            Add(subject.File, subject.What + " " + outcome + ": this depends on $(" + cause + "), which the files read do not set.");
        }
        else
        {
            Add(subject.File, subject.What + " " + outcome + ": this cannot be read without building.");
        }
    }
}