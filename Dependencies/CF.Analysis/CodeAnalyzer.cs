using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CF.Analysis.Fixing;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Fixes;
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
    /// Tells whether a fix is worth looking for in code that breaks a rule, from the rule alone: no code is read.
    /// </summary>
    /// <remarks>
    /// A rule that requires is worth it when every property it requires has a writer that could give the property a value the
    /// rule accepts. A rule that forbids is worth it when at least one way exists: a property of its where that a writer could
    /// give a value the where refuses, or a kind of construct its where names that has a plain form. A rule is never named: the
    /// answer comes from the writers the product has for the words of the rule.
    /// </remarks>
    /// <param name="rule">The rule.</param>
    /// <returns>True when a fix is worth looking for.</returns>
    /// <exception cref="ArgumentNullException">The rule is null.</exception>
    public static bool CanFix(RuleDefinition rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return CanFix(rule, ProductWriters.Catalog);
    }

    internal static bool CanFix(RuleDefinition rule, WriterCatalog writers)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(writers);

        return FixWorth.IsWorthLooking(rule, writers);
    }

    /// <summary>
    /// Fixes the places of one C# file that break one rule, on the text given: a rule and a text in, the fixed and proven text out.
    /// </summary>
    /// <remarks>
    /// The file is not opened: the text is read as the file at the path, which is only a name, with the project folder used as
    /// <see cref="JudgeFile(string, string, RuleDefinition)" /> uses one. Nothing is written, no process is started, the
    /// compiler is asked for no error list and no .editorconfig is read. The text is walked exactly as a review walks it; each
    /// place that breaks the rule is changed by the writer of its word, the changes that do not touch one another are made, and
    /// the new text is walked again, up to five passes. A text with code switched by a symbol (any #if), or that does not parse,
    /// is not fixed. A place beside a directive, or whose line the caller leaves alone, is not changed. The fixed text is
    /// returned only when it is proven: it parses; its tokens and comments are those of the original except the tokens the
    /// writers declared; each fixed place has the value asked and follows the rule; every else belongs to the same if; and no
    /// other active rule reports a place it did not report before. When a proof fails, the original text comes back, with the
    /// reason for every place that was to be fixed. No rule is named: the writers belong to the words of the catalog.
    /// </remarks>
    /// <param name="code">The file as the caller read it, with what to leave alone and the other active rules.</param>
    /// <param name="rule">The rule to fix for, whatever its enabled flag; its paths are not applied.</param>
    /// <returns>The text, the lines of the places fixed, the places not fixed with their reasons, and what the fixes change in what the program does.</returns>
    /// <exception cref="ArgumentNullException">The code, its path or its text, or the rule, is null.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static FixedCode FixFile(CodeToFix code, RuleDefinition rule)
    {
        return FixFile(code, rule, ProductWriters.Catalog);
    }

    internal static FixedCode FixFile(CodeToFix code, RuleDefinition rule, WriterCatalog writers)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(code.Path);
        ArgumentNullException.ThrowIfNull(code.Text);
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(writers);

        var input = new FixInput
        {
            Text = code.Text,
            FilePath = Path.GetFullPath(code.Path),
            ProjectFolder = ProjectFolderOf(code.ProjectFolder),
            IsFragment = false,
            Rule = rule,
            LinesToLeaveAlone = code.LinesToLeaveAlone == null ? Array.Empty<int>() : code.LinesToLeaveAlone,
            ActiveRules = code.ActiveRules == null ? Array.Empty<RuleDefinition>() : code.ActiveRules,
            Writers = writers
        };

        return new FixRun(input).Run();
    }

    /// <summary>
    /// Fixes the places of one piece of C# code that break one rule, as <see cref="FixFile(CodeToFix, RuleDefinition)" /> does.
    /// </summary>
    /// <remarks>
    /// The code is read as a file, or, when it is not one, as statements or one member on their own, exactly as
    /// <see cref="JudgeFragment(string, RuleDefinition)" /> reads it. It has no lines to leave alone and no other rules.
    /// </remarks>
    /// <param name="code">The code.</param>
    /// <param name="rule">The rule to fix for, whatever its enabled flag; its paths are not applied.</param>
    /// <returns>The same answer as <see cref="FixFile(CodeToFix, RuleDefinition)" />.</returns>
    /// <exception cref="ArgumentNullException">The code or the rule is null.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static FixedCode FixFragment(string code, RuleDefinition rule)
    {
        return FixFragment(code, rule, ProductWriters.Catalog);
    }

    internal static FixedCode FixFragment(string code, RuleDefinition rule, WriterCatalog writers)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(writers);

        var input = new FixInput
        {
            Text = code,
            IsFragment = true,
            Rule = rule,
            LinesToLeaveAlone = Array.Empty<int>(),
            ActiveRules = Array.Empty<RuleDefinition>(),
            Writers = writers
        };

        return new FixRun(input).Run();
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
    /// full, as <see cref="AnalyzeFile(string, IReadOnlyList{RuleDefinition})" /> writes it. A class's folder inside its project
    /// is told from the project files met by the same walk of the folder: a file whose name ends in .csproj, whatever its
    /// case, and the project of a file is the nearest folder at or above it, inside the folder given, that holds one. A
    /// file with none has no such property, and nothing above the folder given is looked at.
    /// </remarks>
    /// <param name="folder">The folder; a folder named bin or obj below it is left out.</param>
    /// <param name="rules">The rules to judge, all of them, whatever their enabled flag: the caller passes the ones it wants.</param>
    /// <returns>
    /// The findings: the files in the ordinal order of their full paths, in each the rules in the order given and in each
    /// rule the artifacts in the order of the code; the same rule, line, column and message once in a file. The file of a
    /// finding is the full path. Beside them, the full path of each C# file read, in ordinal order.
    /// </returns>
    /// <exception cref="ArgumentNullException">The folder or the rules are null.</exception>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    /// <exception cref="CodeReadException">A file has a syntax error; the message names the file.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static FolderAnalysis AnalyzeFolder(string folder, IReadOnlyList<RuleDefinition> rules)
    {
        return AnalyzeFolder(folder, null, rules);
    }

    /// <summary>
    /// Finds what the code of every C# file under a folder breaks of the rules, as
    /// <see cref="AnalyzeFolder(string, IReadOnlyList{RuleDefinition})" /> does, with the folder of the folder's own project given
    /// by the caller.
    /// </summary>
    /// <remarks>
    /// The project folder is a path the caller gives: the library does not look at the disk for it, lists nothing because of
    /// it and does not check it. A file with no project file at or above it inside the folder given belongs to that project
    /// folder; a file under a project file met inside the folder belongs to that nearer one. With no project folder, such a
    /// file has no folder inside a project, and a rule that asks about it is not judged.
    /// </remarks>
    /// <param name="folder">The folder; a folder named bin or obj below it is left out.</param>
    /// <param name="projectFolder">The folder that holds the project file of the folder itself, found by the caller at or above it; null when it is not known.</param>
    /// <param name="rules">The rules to judge, all of them, whatever their enabled flag: the caller passes the ones it wants.</param>
    /// <returns>
    /// The findings: the files in the ordinal order of their full paths, in each the rules in the order given and in each
    /// rule the artifacts in the order of the code; the same rule, line, column and message once in a file. The file of a
    /// finding is the full path. Beside them, the full path of each C# file read, in ordinal order.
    /// </returns>
    /// <exception cref="ArgumentNullException">The folder or the rules are null.</exception>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    /// <exception cref="CodeReadException">A file has a syntax error; the message names the file.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static FolderAnalysis AnalyzeFolder(string folder, string projectFolder, IReadOnlyList<RuleDefinition> rules)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(rules);

        var met = SourceFolder.Walk(folder);
        var paths = met.Code;
        var projectFolders = new ProjectFolderMap(folder, met.Projects, projectFolder).Of(paths);
        var source = SourceOf(ProjectName, paths, null);

        using(var analysis = new ProjectAnalysis(source))
        {
            var walked = new FolderArtifacts(analysis, paths, projectFolders);

            Parallel.For(0, paths.Count, walked.Walk);
            walked.ThrowFirstFailure();
            ConstNeeds.Answer(walked.Files);

            var judge = new RuleJudge(rules);
            var findings = new List<Finding>();

            foreach(var file in walked.Files)
            {
                findings.AddRange(judge.Judge(file));
            }

            return new FolderAnalysis(findings, paths);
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
        return AnalyzeFile(file, null, rules);
    }

    /// <summary>
    /// Finds what the code of one C# file breaks of the rules, as <see cref="AnalyzeFile(string, IReadOnlyList{RuleDefinition})" />
    /// does, with the folder of the file's project given by the caller.
    /// </summary>
    /// <remarks>
    /// The project folder is a path the caller gives: the library does not look at the disk for it and does not check it. A
    /// class's folder inside its project is the path from the project folder to the file's own directory, written with forward
    /// slashes and starting with a slash, and a slash alone when the file is beside the project file. With no project folder,
    /// or one that does not hold the file's directory, that property is not written, and a rule that asks about it is not
    /// judged.
    /// </remarks>
    /// <param name="file">The path of the file.</param>
    /// <param name="projectFolder">The folder that holds the file's project file; null when it is not known.</param>
    /// <param name="rules">The rules to judge, all of them, whatever their enabled flag.</param>
    /// <returns>
    /// The findings: the rules in the order given and in each rule the artifacts in the order of the code; the same rule,
    /// line, column and message once. The file of a finding is the full path.
    /// </returns>
    /// <exception cref="ArgumentNullException">The file or the rules are null.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="CodeReadException">The file has a syntax error; the message gives the place in the file and does not name it.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static IReadOnlyList<Finding> AnalyzeFile(string file, string projectFolder, IReadOnlyList<RuleDefinition> rules)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(rules);

        var path = Path.GetFullPath(file);

        if(!File.Exists(path))
            throw new FileNotFoundException("The file does not exist.", path);

        var source = SourceOf(ProjectName, new string[] { path }, null);

        using(var analysis = new ProjectAnalysis(source))
        {
            var walked = WalkFile(analysis, path, projectFolder);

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
        return JudgeFile(file, null, rule);
    }

    /// <summary>
    /// Tells what one rule says of each artifact of its type in one C# file, as <see cref="JudgeFile(string, RuleDefinition)" />
    /// does, with the folder of the file's project given by the caller.
    /// </summary>
    /// <remarks>
    /// The project folder is a path the caller gives, and the library does not check it against the disk; see
    /// <see cref="AnalyzeFile(string, string, IReadOnlyList{RuleDefinition})" />. With no project folder, an artifact whose rule asks
    /// for the folder inside the project is not covered, and says so.
    /// </remarks>
    /// <param name="file">The path of the file.</param>
    /// <param name="projectFolder">The folder that holds the file's project file; null when it is not known.</param>
    /// <param name="rule">The rule to try, whatever its enabled flag.</param>
    /// <returns>One verdict for each artifact of the rule's type, in the order the artifacts start in the code.</returns>
    /// <exception cref="ArgumentNullException">The file or the rule is null.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="CodeReadException">The file has a syntax error; the message gives the place in the file and does not name it.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static IReadOnlyList<ArtifactVerdict> JudgeFile(string file, string projectFolder, RuleDefinition rule)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(rule);

        var path = Path.GetFullPath(file);

        if(!File.Exists(path))
            throw new FileNotFoundException("The file does not exist.", path);

        var source = SourceOf(ProjectName, new string[] { path }, null);

        using(var analysis = new ProjectAnalysis(source))
        {
            var walked = WalkFile(analysis, path, projectFolder);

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

    private static WalkedFile WalkFile(ProjectAnalysis analysis, string path, string projectFolder)
    {
        var model = analysis.ModelOf(path);

        // the caller knows the file, so the message does not name it
        FileWalking.RejectSyntaxErrors(model.SyntaxTree, null);

        return FileWalking.Walk(model, new FileWalk { Path = path, NamedPath = path.Replace('\\', '/'), ProjectFolder = ProjectFolderOf(projectFolder), JoinsConstFields = false });
    }

    // the file's path is made full, so the folder the caller gave is made full too; no disk is looked at
    private static string ProjectFolderOf(string projectFolder)
    {
        if(projectFolder == null)
            return null;

        return Path.GetFullPath(projectFolder);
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