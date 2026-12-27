using System;
using System.Collections.Generic;
using CF.Core.Ports;

namespace CF.Core.Changes;

/// <summary>
/// Reads once more as text the files a language owns that git wrote without lines (the repository says not to compare
/// them, or git takes them for binary), so that each behaves as any other file: what the change touched is judged, an old
/// breach is let go.
/// </summary>
internal sealed class TextDiffRetry
{
    private readonly IGit _git;

    public TextDiffRetry(IGit git)
    {
        _git = git;
    }

    /// <summary>
    /// The files given, in their order, with the lines the second reading found. Only these files are asked for: a caller
    /// drops the ones it does not review first. A file the second reading does not give stays touched on every line: more is
    /// reviewed, never less. A whole review compares nothing, so nothing is read again for it.
    /// </summary>
    /// <param name="repository">The repository that holds both trees.</param>
    /// <param name="changeSet">The change the files belong to.</param>
    /// <param name="files">The files of the change that are reviewed.</param>
    /// <returns>The files to review with their changed lines.</returns>
    public IReadOnlyList<ChangedFile> WithTouchedLines(RepositoryLocation repository, ChangeSet changeSet, IReadOnlyList<ChangedFile> files)
    {
        if(changeSet.IsWholeReview)
            return files;

        var namesOfEachFile = NamesOfFilesWithoutLines(files);

        if(namesOfEachFile.Count == 0)
            return files;

        var diff = _git.ReadDiffAsText(repository, changeSet.BeforeTree, changeSet.Tree, namesOfEachFile);
        var read = UnifiedDiffParser.Parse(diff, NoLanguage);
        var result = new List<ChangedFile>(files.Count);

        foreach(var file in files)
        {
            if(IsWithoutLines(file))
            {
                result.Add(WithLinesOf(file, read));
            }
            else
            {
                result.Add(file);
            }
        }

        return result;
    }

    /// <summary>
    /// A renamed file is asked for with the name it left too, so that git still sees a rename and not a new file.
    /// </summary>
    private static List<IReadOnlyList<string>> NamesOfFilesWithoutLines(IReadOnlyList<ChangedFile> files)
    {
        var namesOfEachFile = new List<IReadOnlyList<string>>();

        foreach(var file in files)
        {
            if(!IsWithoutLines(file))
                continue;

            var names = new List<string> { file.Path };

            if(file.PreviousPath != null)
                names.Add(file.PreviousPath);

            namesOfEachFile.Add(names);
        }

        return namesOfEachFile;
    }

    private static bool IsWithoutLines(ChangedFile file)
    {
        return file.Language != null && file.Status != ChangeStatus.Deleted && TouchesWholeFile(file);
    }

    private static bool TouchesWholeFile(ChangedFile file)
    {
        foreach(var range in file.ChangedLines)
        {
            if(range.IsWholeFile)
                return true;
        }

        return false;
    }

    private static ChangedFile WithLinesOf(ChangedFile file, IReadOnlyList<ChangedFile> read)
    {
        var found = FindByPath(read, file.Path);

        if(found == null || found.ChangedLines.Count == 0 || TouchesWholeFile(found))
            return file;

        return new ChangedFile
        {
            Path = file.Path,
            Language = file.Language,
            Status = file.Status,
            ChangedLines = found.ChangedLines,
            PreviousPath = file.PreviousPath
        };
    }

    private static ChangedFile FindByPath(IReadOnlyList<ChangedFile> files, string path)
    {
        foreach(var file in files)
        {
            if(string.Equals(file.Path, path, StringComparison.Ordinal))
                return file;
        }

        return null;
    }

    // only the lines of the second reading are used: the file keeps the language it has
    private static string NoLanguage(string path)
    {
        return null;
    }
}