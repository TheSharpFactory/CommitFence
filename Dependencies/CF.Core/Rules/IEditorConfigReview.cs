using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Review;

namespace CF.Core.Rules;

/// <summary>
/// The style checks of one review: it takes the .editorconfig files that apply to each source file, then judges the file
/// by the rules and by those files in one reading.
/// </summary>
public interface IEditorConfigReview
{
    /// <summary>
    /// What the style checks could not tell in the files analyzed so far: whole sentences about the review, none of which
    /// names a file. A sentence is here once however many files it is true of. Empty when there is nothing to say.
    /// </summary>
    IReadOnlyList<string> Notes { get; }

    /// <summary>
    /// Takes the .editorconfig files that apply to a source file, before the file is analyzed. Nothing is read from disk.
    /// </summary>
    /// <param name="absoluteSourcePath">The full path of the source file in the working folder.</param>
    /// <param name="configs">The files of the source file's folder chain, outermost first; empty when none applies.</param>
    /// <exception cref="AnalysisNotReadyException">A line that decides a check cannot be read; the message names the file relative to the repository. The source file is then judged by the rules alone.</exception>
    void Prepare(string absoluteSourcePath, IReadOnlyList<ProjectFileText> configs);

    /// <summary>
    /// Finds what the code of one file breaks of the rules and of the checks its .editorconfig files turn on. The code is
    /// the text git holds, the text captured from the working folder or the file at its read path.
    /// Style checks reuse the syntax tree that the language analysis uses for team rules.
    /// </summary>
    /// <param name="file">The file; its read path is the source file's full path, as given to <see cref="Prepare" />.</param>
    /// <param name="project">The file's project; null when none is known.</param>
    /// <param name="rules">The rules to judge; the .editorconfig checks do not need one.</param>
    /// <param name="styleNote">Why a check that is on was not made on this text; null otherwise.</param>
    /// <returns>The findings of the rules, then those of the .editorconfig checks.</returns>
    /// <exception cref="CodeReadException">The code cannot be parsed.</exception>
    /// <exception cref="AnalysisNotReadyException">The analysis cannot run on this machine.</exception>
    IReadOnlyList<Finding> AnalyzeFile(FileToReview file, ProjectContext project, IReadOnlyList<RuleDefinition> rules, out string styleNote);

    /// <summary>
    /// Finds what the code of every file under a folder breaks of the rules, as <see cref="ICodeAnalysis.AnalyzeFolder" />
    /// does, and of the checks turned on for the source files given to <see cref="Prepare" />, on the syntax tree the rules
    /// are judged on. A file that was not prepared, or has no check on, is judged by the rules alone. No .editorconfig file
    /// is read.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="project">The project of the folder itself, with the folders to leave out; null when nothing is known.</param>
    /// <param name="above">The texts of the nearest build files at or above the folder that every project below them reads; null for none.</param>
    /// <param name="rules">The rules to judge; the .editorconfig checks do not need one.</param>
    /// <returns>The files read and the notes, with the findings in the order of the files: in each, those of the rules, then those of the .editorconfig checks. The file of a finding is the full path as the folder spells it.</returns>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    /// <exception cref="CodeReadException">A file cannot be parsed.</exception>
    /// <exception cref="AnalysisNotReadyException">The analysis cannot run on this machine.</exception>
    FolderAnalysis AnalyzeFolder(string folder, ProjectContext project, IReadOnlyList<ProjectFileText> above, IReadOnlyList<RuleDefinition> rules);
}