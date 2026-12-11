using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Fixes;

namespace CF.Core.Rules;

/// <summary>
/// What judges the code of one language against the rules, as the language's plug-in answers it: the review gives it
/// the prepared rules and a place to read, and it gives back the findings.
/// </summary>
public interface ICodeAnalysis
{
    /// <summary>
    /// The identifier of the language it judges, such as csharp.
    /// </summary>
    string LanguageId { get; }

    /// <summary>
    /// Whether the path is a file of code it reads.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>True for a file of code of its language, whatever the case of its ending.</returns>
    bool JudgesFile(string path);

    /// <summary>
    /// Why code judged on its own, with no build and no other file, cannot answer the rule: a rule that is tried on sample
    /// code, or judged in a file alone.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <returns>Nothing when code judged on its own answers the rule; otherwise the reason, in plain words.</returns>
    string WhyNotJudgedAlone(RuleDefinition rule);

    /// <summary>
    /// Whether the text has code that a symbol switches on or off.
    /// </summary>
    /// <param name="code">The text of a file.</param>
    /// <returns>True when the text has conditional sections; it may be true for a text that was read whole.</returns>
    bool HasCodeSwitchedBySymbols(string code);

    /// <summary>
    /// Reads what the build of a project adds to every file of its code, from the texts of the project's files the caller
    /// read: nothing is opened and nothing is built.
    /// </summary>
    /// <param name="folder">The full path of the folder that holds the project file; null when the code has no project.</param>
    /// <param name="files">The texts the caller read: the project files in the folder and the nearest files at or above it that the build of every project below them reads, never above the repository's folder.</param>
    /// <returns>The project as the analysis knows it, with what it could not tell; never null.</returns>
    ProjectContext ReadProject(string folder, IReadOnlyList<ProjectFileText> files);

    /// <summary>
    /// Finds what the code of every file under a folder breaks of the rules.
    /// </summary>
    /// <remarks>
    /// The files whose projects add the same directives are one group; each group is judged in a reading of the whole folder
    /// with its own directives, and every file is among the files read.
    /// </remarks>
    /// <param name="folder">The folder.</param>
    /// <param name="project">The project of the folder itself, as <see cref="ReadProject(string, IReadOnlyList{ProjectFileText})" /> read it from the project file the caller found at or above the folder, or from the shared build files alone when there is none; null when nothing is known. A file under a project file met inside the folder belongs to that nearer one.</param>
    /// <param name="above">The texts of the nearest files at or above the folder, never above the repository's folder, that the build of every project below them reads: a project met inside the folder is read with them when the folder holds no nearer ones; null for none.</param>
    /// <param name="rules">The rules to judge.</param>
    /// <returns>The findings, each with the full path of its file, the full path of each file of code it read, and the notes of the projects it read itself.</returns>
    /// <exception cref="CodeReadException">A file has a syntax error.</exception>
    /// <exception cref="AnalysisNotReadyException">The analysis cannot run on this machine.</exception>
    FolderAnalysis AnalyzeFolder(string folder, ProjectContext project, IReadOnlyList<ProjectFileText> above, IReadOnlyList<RuleDefinition> rules);

    /// <summary>
    /// Finds what the code of one file breaks of the rules.
    /// </summary>
    /// <param name="file">The path of the file.</param>
    /// <param name="project">The file's project, as <see cref="ReadProject(string, IReadOnlyList{ProjectFileText})" /> read it; null when none is known.</param>
    /// <param name="rules">The rules to judge.</param>
    /// <returns>The findings, each with the full path of the file.</returns>
    /// <exception cref="CodeReadException">The file has a syntax error.</exception>
    /// <exception cref="AnalysisNotReadyException">The analysis cannot run on this machine.</exception>
    IReadOnlyList<Finding> AnalyzeFile(string file, ProjectContext project, IReadOnlyList<RuleDefinition> rules);

    /// <summary>
    /// Finds what the code of one file breaks of the rules, from the file's text the caller read earlier: the text is judged
    /// as the file at the path, exactly as <see cref="AnalyzeFile(string, ProjectContext, IReadOnlyList{RuleDefinition})" />
    /// judges the file it reads, and the file is never opened.
    /// </summary>
    /// <remarks>
    /// An analysis that does not answer this way refuses: the text is never judged as code with no file, where the rules that
    /// read a file's name or folder would go unjudged without a word.
    /// </remarks>
    /// <param name="file">The path of the file the text is the text of; it is not opened.</param>
    /// <param name="text">The text of the file, as the caller read it.</param>
    /// <param name="project">The file's project, as <see cref="ReadProject(string, IReadOnlyList{ProjectFileText})" /> read it; null when none is known.</param>
    /// <param name="rules">The rules to judge.</param>
    /// <returns>The findings, each with the full path of the file.</returns>
    /// <exception cref="CodeReadException">The text has a syntax error.</exception>
    /// <exception cref="AnalysisNotReadyException">The analysis cannot run on this machine, or does not judge a file's text it is given.</exception>
    IReadOnlyList<Finding> AnalyzeFile(string file, string text, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
    {
        throw new AnalysisNotReadyException("this analysis does not judge a file's text it is given under the file's name");
    }

    /// <summary>
    /// Finds what one piece of code breaks of the rules.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="project">The project the code belongs to, as <see cref="ReadProject(string, IReadOnlyList{ProjectFileText})" /> read it; null when none is known. Only the directives it adds are used: the code has no file.</param>
    /// <param name="rules">The rules to judge.</param>
    /// <returns>The findings, with no file.</returns>
    /// <exception cref="CodeReadException">The code cannot be parsed.</exception>
    /// <exception cref="AnalysisNotReadyException">The analysis cannot run on this machine.</exception>
    IReadOnlyList<Finding> AnalyzeFragment(string code, ProjectContext project, IReadOnlyList<RuleDefinition> rules);

    /// <summary>
    /// Tells what a rule says of each artifact of its type in one piece of code, to try the rule on it: the code is read as
    /// <see cref="AnalyzeFragment(string, ProjectContext, IReadOnlyList{RuleDefinition})" /> reads code with no project.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="rule">The rule to try.</param>
    /// <returns>One verdict for each artifact of the rule's type, in the order the artifacts start in the code. The paths of the rule are not applied.</returns>
    /// <exception cref="CodeReadException">The code cannot be parsed.</exception>
    /// <exception cref="AnalysisNotReadyException">The analysis cannot run on this machine.</exception>
    IReadOnlyList<ArtifactVerdict> JudgeFragment(string code, RuleDefinition rule);

    /// <summary>
    /// Tells what a rule says of each artifact of its type in one file, to try the rule on it: the file is read as
    /// <see cref="AnalyzeFile(string, ProjectContext, IReadOnlyList{RuleDefinition})" /> reads it.
    /// </summary>
    /// <param name="file">The path of the file.</param>
    /// <param name="project">The file's project, as <see cref="ReadProject(string, IReadOnlyList{ProjectFileText})" /> read it; null when none is known.</param>
    /// <param name="rule">The rule to try.</param>
    /// <returns>One verdict for each artifact of the rule's type, in the order the artifacts start in the code. The paths of the rule are not applied.</returns>
    /// <exception cref="CodeReadException">The file has a syntax error.</exception>
    /// <exception cref="AnalysisNotReadyException">The analysis cannot run on this machine.</exception>
    IReadOnlyList<ArtifactVerdict> JudgeFile(string file, ProjectContext project, RuleDefinition rule);

    /// <summary>
    /// Whether a fix is worth looking for in code that breaks the rule, from the rule alone: no code is read.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <returns>True when a fix is worth looking for; false when no writer of the language could fix a place that breaks the rule.</returns>
    bool CanFix(RuleDefinition rule);

    /// <summary>
    /// Fixes the places of one file that break one rule, on the text given: nothing is opened, nothing is written and no
    /// program is started.
    /// </summary>
    /// <param name="code">The file as the caller read it, with the lines to leave alone and the other active rules.</param>
    /// <param name="rule">The rule to fix for; its paths are not applied.</param>
    /// <returns>The text, the lines of the places fixed, the places not fixed with their reasons, and what the fixes change in what the program does.</returns>
    /// <exception cref="AnalysisNotReadyException">The analysis cannot run on this machine.</exception>
    FixedCode FixFile(CodeToFix code, RuleDefinition rule);
}