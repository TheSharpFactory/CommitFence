using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.Analysis;

/// <summary>
/// Reads what C# code means, with no build and no file written: the code of a folder, of one file, or a fragment of code.
/// </summary>
/// <remarks>
/// The code is read against the reference assemblies of the .NET installed on this machine. A name that cannot be
/// resolved, such as a type of a package or code that a generator writes, is skipped: it gives no fact and is no error.
/// </remarks>
public static class CodeAnalyzer
{
    internal static IReadOnlyList<string> Symbols { get; } = new string[] { "TRACE", "DEBUG" };

    private static string ProjectName { get; } = "Analysis";

    /// <summary>
    /// Analyses every C# file under a folder as one unit; the files are read from disk, in parallel.
    /// </summary>
    /// <param name="folder">The folder; a folder named bin or obj below it is left out.</param>
    /// <returns>The facts of each file, in the ordinal order of the full paths.</returns>
    /// <exception cref="ArgumentNullException">The folder is null.</exception>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static AnalysisResult AnalyzeFolder(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);

        var paths = SourceFolder.FilesUnder(folder);
        var source = SourceOf(ProjectName, paths, null);

        using(var analysis = new ProjectAnalysis(source))
        {
            var collected = new FolderFacts(analysis, paths);

            Parallel.For(0, paths.Count, collected.Collect);

            return new AnalysisResult(collected.Files);
        }
    }

    /// <summary>
    /// Analyses one piece of C# text as one unit of one file.
    /// </summary>
    /// <param name="code">The code; it need not compile on its own.</param>
    /// <returns>The one analysed file, whose path is null.</returns>
    /// <exception cref="ArgumentNullException">The code is null.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static AnalysisResult AnalyzeFragment(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        var source = SourceOf(ProjectName, Array.Empty<string>(), code);

        using(var analysis = new ProjectAnalysis(source))
        {
            var facts = analysis.FactsOf(analysis.FragmentFile);
            var file = new AnalyzedFile(null, facts);

            return new AnalysisResult(new AnalyzedFile[] { file });
        }
    }

    /// <summary>
    /// Finds what the code of every C# file under a folder breaks of the rules, as one unit and with no build: the files are
    /// read from disk, in parallel, and what the code means is told by the compiler's workspace.
    /// </summary>
    /// <remarks>
    /// The paths of the rules are not applied: the library does not know the root of the repository, so the caller keeps
    /// the findings of the files a rule is for. A rule of another language, or for something that is not C# code (a
    /// project file, a solution, the compiler's warnings), finds nothing. A property a condition asks about that an artifact
    /// lacks (the compiler gave no answer for it) keeps that artifact out of the rule; no exception comes of it. Whether a const
    /// field is needed as a constant is told from all the files of the folder. A class's folder is its file's own directory, in
    /// full, as <see cref="AnalyzeFile(string, IReadOnlyList{RuleDefinition})" /> writes it.
    /// </remarks>
    /// <param name="folder">The folder; a folder named bin or obj below it is left out.</param>
    /// <param name="rules">The rules to judge, all of them, whatever their enabled flag: the caller passes the ones it wants.</param>
    /// <returns>
    /// The findings: the files in the ordinal order of their full paths, in each the rules in the order given and in each
    /// rule the artifacts in the order of the code; the same rule, line, column and message once in a file. The file of a
    /// finding is the full path.
    /// </returns>
    /// <exception cref="ArgumentNullException">The folder or the rules are null.</exception>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    /// <exception cref="CodeReadException">A file has a syntax error; the message names the file.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static IReadOnlyList<Finding> AnalyzeFolder(string folder, IReadOnlyList<RuleDefinition> rules)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(rules);

        var paths = SourceFolder.FilesUnder(folder);
        var source = SourceOf(ProjectName, paths, null);

        using(var analysis = new ProjectAnalysis(source))
        {
            var walked = new FolderArtifacts(analysis, paths);

            Parallel.For(0, paths.Count, walked.Walk);
            walked.ThrowFirstFailure();
            ConstNeeds.Answer(walked.Files);

            var judge = new RuleJudge(rules);
            var findings = new List<Finding>();

            foreach(var file in walked.Files)
            {
                findings.AddRange(judge.Judge(file));
            }

            return findings;
        }
    }

    /// <summary>
    /// Finds what one piece of C# code breaks of the rules, as one unit of one file and with no build.
    /// </summary>
    /// <remarks>
    /// The code is read as a file, or, when it is not one, as statements or one member on their own. It has no file, so the
    /// four properties that read a file's name or folder are not written, and a rule that asks about one is not judged; and
    /// whether a const field is needed as a constant, which one file cannot tell, is not written either. The paths of the
    /// rules are not applied.
    /// </remarks>
    /// <param name="code">The code.</param>
    /// <param name="rules">The rules to judge, all of them, whatever their enabled flag.</param>
    /// <returns>
    /// The findings: the rules in the order given and in each rule the artifacts in the order of the code; the same rule,
    /// line, column and message once. The file of a finding is null.
    /// </returns>
    /// <exception cref="ArgumentNullException">The code or the rules are null.</exception>
    /// <exception cref="CodeReadException">The code cannot be parsed, as a file or as a script.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static IReadOnlyList<Finding> AnalyzeFragment(string code, IReadOnlyList<RuleDefinition> rules)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(rules);

        var source = FragmentSource(code);

        using(var analysis = new ProjectAnalysis(source))
        {
            var walked = WalkFragment(analysis);

            return new RuleJudge(rules).Judge(walked);
        }
    }

    /// <summary>
    /// Finds what the code of one C# file breaks of the rules, as one unit of one file and with no build: the file is read
    /// from disk.
    /// </summary>
    /// <remarks>
    /// The file is read as a file, never as statements or one member on their own. Its name is known, so the four properties
    /// that read a file's name or folder are written: a class's folder is the file's own directory, in full, written with
    /// forward slashes and starting with a slash (the library does not know the root of a repository). Whether a const field
    /// is needed as a constant, which one file cannot tell, is not written, and a rule that asks about it is not judged. The
    /// paths of the rules are not applied.
    /// </remarks>
    /// <param name="file">The path of the file.</param>
    /// <param name="rules">The rules to judge, all of them, whatever their enabled flag.</param>
    /// <returns>
    /// The findings: the rules in the order given and in each rule the artifacts in the order of the code; the same rule,
    /// line, column and message once. The file of a finding is the full path.
    /// </returns>
    /// <exception cref="ArgumentNullException">The file or the rules are null.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="CodeReadException">The file has a syntax error; the message gives the place in the file and does not name it.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static IReadOnlyList<Finding> AnalyzeFile(string file, IReadOnlyList<RuleDefinition> rules)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(rules);

        var path = Path.GetFullPath(file);

        if(!File.Exists(path))
            throw new FileNotFoundException("The file does not exist.", path);

        var source = SourceOf(ProjectName, new string[] { path }, null);

        using(var analysis = new ProjectAnalysis(source))
        {
            var walked = WalkFile(analysis, path);

            return new RuleJudge(rules).Judge(walked);
        }
    }

    /// <summary>
    /// Tells what one rule says of each artifact of its type in one piece of C# code, as one unit of one file and with no build:
    /// it breaks it, follows it, or does not cover it, with the reason.
    /// </summary>
    /// <remarks>
    /// The code is read exactly as <see cref="AnalyzeFragment(string, IReadOnlyList{RuleDefinition})" /> reads it. The paths of
    /// the rule are not applied. A rule of another language gives no verdict. An artifact lacking a property a condition names
    /// (the compiler had no answer, or the code has no file) is not covered, and says so.
    /// </remarks>
    /// <param name="code">The code.</param>
    /// <param name="rule">The rule to try, whatever its enabled flag.</param>
    /// <returns>One verdict for each artifact of the rule's type, in the order the artifacts start in the code.</returns>
    /// <exception cref="ArgumentNullException">The code or the rule is null.</exception>
    /// <exception cref="CodeReadException">The code cannot be parsed, as a file or as a script.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static IReadOnlyList<ArtifactVerdict> JudgeFragment(string code, RuleDefinition rule)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(rule);

        var source = FragmentSource(code);

        using(var analysis = new ProjectAnalysis(source))
        {
            var walked = WalkFragment(analysis);

            return TrialJudge.Judge(walked, rule);
        }
    }

    /// <summary>
    /// Tells what one rule says of each artifact of its type in one C# file, as one unit of one file and with no build: it
    /// breaks it, follows it, or does not cover it, with the reason.
    /// </summary>
    /// <remarks>
    /// The file is read exactly as <see cref="AnalyzeFile(string, IReadOnlyList{RuleDefinition})" /> reads it, whatever its
    /// ending, and its name is known. The paths of the rule are not applied. A rule of another language gives no verdict. An
    /// artifact lacking a property a condition names (the compiler had no answer, or whether a const field is needed as a
    /// constant) is not covered, and says so.
    /// </remarks>
    /// <param name="file">The path of the file.</param>
    /// <param name="rule">The rule to try, whatever its enabled flag.</param>
    /// <returns>One verdict for each artifact of the rule's type, in the order the artifacts start in the code.</returns>
    /// <exception cref="ArgumentNullException">The file or the rule is null.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="CodeReadException">The file has a syntax error; the message gives the place in the file and does not name it.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static IReadOnlyList<ArtifactVerdict> JudgeFile(string file, RuleDefinition rule)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(rule);

        var path = Path.GetFullPath(file);

        if(!File.Exists(path))
            throw new FileNotFoundException("The file does not exist.", path);

        var source = SourceOf(ProjectName, new string[] { path }, null);

        using(var analysis = new ProjectAnalysis(source))
        {
            var walked = WalkFile(analysis, path);

            return TrialJudge.Judge(walked, rule);
        }
    }

    private static ProjectSource FragmentSource(string code)
    {
        var source = SourceOf(ProjectName, Array.Empty<string>(), code);

        source.FragmentKind = FragmentSyntax.KindOf(code);

        return source;
    }

    private static WalkedFile WalkFragment(ProjectAnalysis analysis)
    {
        var model = analysis.ModelOf(analysis.FragmentFile);

        return FileWalking.Walk(model, new FileWalk { Path = null, NamedPath = null, JoinsConstFields = false });
    }

    private static WalkedFile WalkFile(ProjectAnalysis analysis, string path)
    {
        var model = analysis.ModelOf(path);

        // the caller knows the file, so the message does not name it
        FileWalking.RejectSyntaxErrors(model.SyntaxTree, null);

        return FileWalking.Walk(model, new FileWalk { Path = path, NamedPath = path.Replace('\\', '/'), JoinsConstFields = false });
    }

    private static ProjectSource SourceOf(string name, IReadOnlyList<string> files, string fragment)
    {
        return new ProjectSource
        {
            Name = name,
            Files = files,
            Fragment = fragment,
            References = ReferenceAssemblies.Installed(),
            Symbols = Symbols
        };
    }
}