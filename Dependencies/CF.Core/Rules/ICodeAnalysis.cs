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
    /// Finds what the code of every file under a folder breaks of the rules.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="projectFolder">The full path of the folder that holds the project file of the folder itself, as the caller found it at or above the folder; null when none is known. A file under a project file met inside the folder belongs to that nearer one.</param>
    /// <param name="rules">The rules to judge.</param>
    /// <returns>The findings, each with the full path of its file, and the full path of each file of code it read.</returns>
    /// <exception cref="CodeReadException">A file has a syntax error.</exception>
    /// <exception cref="AnalysisNotReadyException">The analysis cannot run on this machine.</exception>
    FolderAnalysis AnalyzeFolder(string folder, string projectFolder, IReadOnlyList<RuleDefinition> rules);

    /// <summary>
    /// Finds what the code of one file breaks of the rules.
    /// </summary>
    /// <param name="file">The path of the file.</param>
    /// <param name="projectFolder">The full path of the folder that holds the file's project file, as the caller found it; null when none is known.</param>
    /// <param name="rules">The rules to judge.</param>
    /// <returns>The findings, each with the full path of the file.</returns>
    /// <exception cref="CodeReadException">The file has a syntax error.</exception>
    /// <exception cref="AnalysisNotReadyException">The analysis cannot run on this machine.</exception>
    IReadOnlyList<Finding> AnalyzeFile(string file, string projectFolder, IReadOnlyList<RuleDefinition> rules);

    /// <summary>
    /// Finds what one piece of code breaks of the rules.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="rules">The rules to judge.</param>
    /// <returns>The findings, with no file.</returns>
    /// <exception cref="CodeReadException">The code cannot be parsed.</exception>
    /// <exception cref="AnalysisNotReadyException">The analysis cannot run on this machine.</exception>
    IReadOnlyList<Finding> AnalyzeFragment(string code, IReadOnlyList<RuleDefinition> rules);

    /// <summary>
    /// Tells what a rule says of each artifact of its type in one piece of code, to try the rule on it: the code is read as
    /// <see cref="AnalyzeFragment(string, IReadOnlyList{RuleDefinition})" /> reads it.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="rule">The rule to try.</param>
    /// <returns>One verdict for each artifact of the rule's type, in the order the artifacts start in the code. The paths of the rule are not applied.</returns>
    /// <exception cref="CodeReadException">The code cannot be parsed.</exception>
    /// <exception cref="AnalysisNotReadyException">The analysis cannot run on this machine.</exception>
    IReadOnlyList<ArtifactVerdict> JudgeFragment(string code, RuleDefinition rule);

    /// <summary>
    /// Tells what a rule says of each artifact of its type in one file, to try the rule on it: the file is read as
    /// <see cref="AnalyzeFile(string, string, IReadOnlyList{RuleDefinition})" /> reads it.
    /// </summary>
    /// <param name="file">The path of the file.</param>
    /// <param name="projectFolder">The full path of the folder that holds the file's project file, as the caller found it; null when none is known.</param>
    /// <param name="rule">The rule to try.</param>
    /// <returns>One verdict for each artifact of the rule's type, in the order the artifacts start in the code. The paths of the rule are not applied.</returns>
    /// <exception cref="CodeReadException">The file has a syntax error.</exception>
    /// <exception cref="AnalysisNotReadyException">The analysis cannot run on this machine.</exception>
    IReadOnlyList<ArtifactVerdict> JudgeFile(string file, string projectFolder, RuleDefinition rule);

    /// <summary>
    /// Whether a fix is worth looking for in code that breaks the rule, from the rule alone: no code is read.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <returns>True when a fix is worth looking for; false when no writer of the language could fix a place that breaks the rule.</returns>
    bool CanFix(RuleDefinition rule);

    /// <summary>
    /// Whether the fix of the rule needs the folder of the project the file belongs to.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <returns>True when a condition of the rule asks about the folder of the project.</returns>
    bool NeedsProjectFolder(RuleDefinition rule);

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