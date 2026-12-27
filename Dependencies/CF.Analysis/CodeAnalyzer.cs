using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CF.Analysis.Build;
using CF.Analysis.Fixing;
using CF.Analysis.Style;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Review;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;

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
    /// The file is not opened: the text is read as the file at the path, which is only a name, with the folder of the project used as
    /// <see cref="JudgeFile(string, ProjectContext, RuleDefinition)" /> uses one. Nothing is written, no process is started, the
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
            ProjectFolder = ProjectFolderOf(FolderOf(code.Project)),
            GlobalUsings = GlobalUsingsOf(code.Project),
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
    /// Reads what the build of a C# project adds to every file of its code, from the texts of its build files: nothing is
    /// opened and nothing is built.
    /// </summary>
    /// <remarks>
    /// The global usings are the ones the SDK would write: the SDK's own list, read from the installed .NET, when the project
    /// sets ImplicitUsings, and the project's Using items, in the order MSBuild imports Directory.Build.props, the project
    /// file and Directory.Build.targets. Conditions are read for the properties the files set and the target framework; what
    /// cannot be told without building goes the way of fewer usings, and a note says so. Each project file in the folder, and
    /// each of its target frameworks, is read on its own, and the code gets the usings every one of them gets. An
    /// <c>Import</c> of a file is not followed: a project that has one gets no global using, and a note says so.
    /// </remarks>
    /// <param name="folder">The full path of the folder that holds the project file; null when the code has no project, and then nothing is added.</param>
    /// <param name="files">The texts of the project files in the folder and of the nearest Directory.Build.props and Directory.Build.targets the caller read; any other file is not taken.</param>
    /// <returns>The project, with its global usings and what could not be told; never null.</returns>
    /// <exception cref="ArgumentNullException">The files are null.</exception>
    public static ProjectContext ReadProject(string folder, IReadOnlyList<ProjectFileText> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        return BuildUsings.Read(folder, files);
    }

    /// <summary>
    /// Whether the build of every C# project at or below a file's folder reads the file, the nearest one of its name.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>True for Directory.Build.props and Directory.Build.targets, their names compared as the file system of this machine compares names.</returns>
    public static bool IsSharedBuildFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        return BuildFileNames.IsShared(path);
    }

    /// <summary>
    /// Whether the text of an .editorconfig file says, ahead of its first section, that no file above it applies.
    /// </summary>
    /// <param name="text">The text of the file.</param>
    /// <returns>True for a file that says it is the root.</returns>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    public static bool IsEditorConfigRoot(string text)
    {
        return EditorConfigStyle.IsRoot(text);
    }

    /// <summary>
    /// Starts the style checks of one review of one repository. What it keeps of the .editorconfig files lives only as long
    /// as the object, so a review of another version of the files takes a new one.
    /// </summary>
    /// <param name="repositoryFolder">The path of the repository's folder, which the named .editorconfig lines are told relative to.</param>
    /// <returns>The review.</returns>
    /// <exception cref="ArgumentNullException">The folder is null.</exception>
    public static IEditorConfigReview CreateEditorConfigReview(string repositoryFolder)
    {
        return new CSharpEditorConfigReview(repositoryFolder);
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
    /// file with none has no such property, and nothing above the folder given is looked at. The projects the walk meets are
    /// read as <see cref="ReadProject(string, IReadOnlyList{ProjectFileText})" /> reads them, with the Directory.Build.props and
    /// Directory.Build.targets the same walk meets. Global usings apply to a whole compilation: when the projects of the folder
    /// add different ones, the files whose projects add the same ones are one group, and each group is judged in a compilation
    /// of the whole folder with its own usings, as
    /// <see cref="AnalyzeFolder(string, ProjectContext, IReadOnlyList{ProjectFileText}, IReadOnlyList{RuleDefinition})" /> says.
    /// </remarks>
    /// <param name="folder">The folder; a folder named bin or obj below it is left out.</param>
    /// <param name="rules">The rules to judge, all of them, whatever their enabled flag: the caller passes the ones it wants.</param>
    /// <returns>
    /// The findings: the files in the ordinal order of their full paths, in each the rules in the order given and in each
    /// rule the artifacts in the order of the code; the same rule, line, column and message once in a file. The file of a
    /// finding is the full path. Beside them, the full path of each C# file read, in ordinal order, and the notes of the
    /// projects read.
    /// </returns>
    /// <exception cref="ArgumentNullException">The folder or the rules are null.</exception>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    /// <exception cref="CodeReadException">A file has a syntax error; the message names the file.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static FolderAnalysis AnalyzeFolder(string folder, IReadOnlyList<RuleDefinition> rules)
    {
        return AnalyzeFolder(folder, null, null, rules);
    }

    /// <summary>
    /// Finds what the code of every C# file under a folder breaks of the rules, as
    /// <see cref="AnalyzeFolder(string, IReadOnlyList{RuleDefinition})" /> does, with the folder's own project and the build
    /// files above the folder given by the caller.
    /// </summary>
    /// <remarks>
    /// The project and the build files are what the caller read: the library does not look at the disk for them and does not
    /// check them. A file with no project file at or above it inside the folder given belongs to that project; a file under a
    /// project file met inside the folder belongs to that nearer one, which is read with the nearest Directory.Build.props and
    /// Directory.Build.targets the walk meets at or above it, or else with the ones the caller read at or above the folder.
    /// Global usings apply to a whole compilation. When the projects of the folder add different ones, a using whose namespace
    /// or type exists nowhere in what is read is left out first, and the files whose projects add the same ones are one group.
    /// Each group is judged in its own compilation, which reads every file of the folder with that group's usings, so the code
    /// of a file resolves what the other files declare; the compilation of the largest group is the one the usings were
    /// checked in, and each other group reads and parses the files once more. A file of another group that declares, directly
    /// in the global namespace, the name an alias of the group gives is left out of that group's compilation: beside the alias
    /// the name would resolve to neither. Each file is walked once, in its own group's compilation, and whether a const field
    /// is needed as a constant is told from all of them. With no project folder, a file with no project file inside the folder
    /// has no folder inside a project, and a rule that asks about it is not judged. A folder the project's
    /// <see cref="ProjectContext.Exclusions" /> leave out, the folder given included, is neither opened nor listed: none of
    /// its C# files, project files or shared build files is read, and when every folder is left out nothing is read and
    /// nothing is found.
    /// </remarks>
    /// <param name="folder">The folder; a folder named bin or obj below it is left out.</param>
    /// <param name="project">The project of the folder itself, as <see cref="ReadProject(string, IReadOnlyList{ProjectFileText})" /> read it, with the folders to leave out; null when nothing is known.</param>
    /// <param name="above">The texts of the nearest Directory.Build.props and Directory.Build.targets at or above the folder, never above the repository's folder; null for none.</param>
    /// <param name="rules">The rules to judge, all of them, whatever their enabled flag: the caller passes the ones it wants.</param>
    /// <returns>
    /// The findings: the files in the ordinal order of their full paths, in each the rules in the order given
    /// and in each rule the artifacts in the order of the code; the same rule, line, column and message once in a file. The
    /// file of a finding is the full path. Beside them, the full path of each C# file read, in ordinal order, and the notes of
    /// the projects the walk met.
    /// </returns>
    /// <exception cref="ArgumentNullException">The folder or the rules are null.</exception>
    /// <exception cref="DirectoryNotFoundException">The folder does not exist.</exception>
    /// <exception cref="CodeReadException">A file has a syntax error; the message names the file.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static FolderAnalysis AnalyzeFolder(string folder, ProjectContext project, IReadOnlyList<ProjectFileText> above, IReadOnlyList<RuleDefinition> rules)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(rules);

        return AnalyzeReviewedFolder(folder, project, above, new FolderChecks(rules));
    }

    // the one reading of a folder: the public analysis gives it the rules alone, a review its style checks too
    internal static FolderAnalysis AnalyzeReviewedFolder(string folder, ProjectContext project, IReadOnlyList<ProjectFileText> above, FolderChecks checks)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(checks);

        var met = SourceFolder.Walk(folder, ExclusionsOf(project));
        var paths = met.Code;
        var projectFolders = new ProjectFolderMap(folder, met.Projects, FolderOf(project)).Of(paths);
        var projects = new FolderProjects(folder, met, project, above);
        var reading = (FolderReading)null;
        var firstWalked = false;

        using(var analysis = new ProjectAnalysis(SourceOf(paths, null, Array.Empty<string>())))
        {
            reading = projects.Choose(paths, projectFolders, analysis, checks);

            // the compilation the groups were chosen in is the one the largest group is judged in, when it reads every file
            if(reading.Groups[0].Sources.Count == paths.Count)
            {
                WalkGroup(analysis, reading.Groups[0], projectFolders, checks);
                firstWalked = true;
            }
        }

        for(var i = firstWalked ? 1 : 0; i < reading.Groups.Count; i++)
        {
            var group = reading.Groups[i];

            using(var analysis = new ProjectAnalysis(SourceOf(group.Sources, null, Array.Empty<string>())))
            {
                WalkGroup(analysis, group, projectFolders, checks);
            }
        }

        return Judge(paths, checks, projects.Notes);
    }

    // each file of the group is walked in the group's compilation, with the group's global usings
    private static void WalkGroup(ProjectAnalysis analysis, FolderGroup group, Dictionary<string, string> projectFolders, FolderChecks checks)
    {
        analysis.AddGlobalUsings(group.Lines);
        analysis.MakeCompilation();

        var artifacts = new FolderArtifacts(analysis, group.Files, projectFolders, checks);

        Parallel.For(0, group.Files.Count, artifacts.Walk);
        artifacts.ThrowFirstFailure();

        for(var i = 0; i < group.Files.Count; i++)
        {
            checks.Take(group.Files[i], artifacts.Files[i], artifacts.Styles[i]);
        }
    }

    // in the order of the paths, each file's rule findings and then its style findings
    private static FolderAnalysis Judge(IReadOnlyList<string> paths, FolderChecks checks, IReadOnlyList<ProjectNote> notes)
    {
        var files = new List<WalkedFile>(paths.Count);

        foreach(var path in paths)
        {
            files.Add(checks.WalkedOf(path));
        }

        ConstNeeds.Answer(files);

        var judge = new RuleJudge(checks.Rules);
        var findings = new List<Finding>();

        for(var i = 0; i < files.Count; i++)
        {
            findings.AddRange(judge.Judge(files[i]));
            findings.AddRange(checks.StyleFindingsOf(paths[i]));
        }

        return new FolderAnalysis(findings, paths, notes);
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
        return AnalyzeFragment(code, null, rules);
    }

    /// <summary>
    /// Finds what one piece of C# code breaks of the rules, as <see cref="AnalyzeFragment(string, IReadOnlyList{RuleDefinition})" />
    /// does, read with the global usings of the project it belongs to.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="project">The project the code belongs to, as <see cref="ReadProject(string, IReadOnlyList{ProjectFileText})" /> read it; null when none is known. Its folder is not used: the code has no file.</param>
    /// <param name="rules">The rules to judge, all of them, whatever their enabled flag.</param>
    /// <returns>The same answer as <see cref="AnalyzeFragment(string, IReadOnlyList{RuleDefinition})" />.</returns>
    /// <exception cref="ArgumentNullException">The code or the rules are null.</exception>
    /// <exception cref="CodeReadException">The code cannot be parsed, as a file or as a script.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static IReadOnlyList<Finding> AnalyzeFragment(string code, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(rules);

        var walked = WalkText(FragmentSource(code, project), null);

        return new RuleJudge(rules).Judge(walked);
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
    /// does, with the file's project given by the caller.
    /// </summary>
    /// <remarks>
    /// The project is what the caller read: the library does not look at the disk for it and does not check it. The file is
    /// read with the project's global usings. A class's folder inside its project is the path from the project folder to the
    /// file's own directory, written with forward slashes and starting with a slash, and a slash alone when the file is beside
    /// the project file. With no project folder, or one that does not hold the file's directory, that property is not
    /// written, and a rule that asks about it is not judged.
    /// </remarks>
    /// <param name="file">The path of the file.</param>
    /// <param name="project">The file's project, as <see cref="ReadProject(string, IReadOnlyList{ProjectFileText})" /> read it; null when none is known.</param>
    /// <param name="rules">The rules to judge, all of them, whatever their enabled flag.</param>
    /// <returns>
    /// The findings: the rules in the order given and in each rule the artifacts in the order of the code; the same rule,
    /// line, column and message once. The file of a finding is the full path.
    /// </returns>
    /// <exception cref="ArgumentNullException">The file or the rules are null.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="CodeReadException">The file has a syntax error; the message gives the place in the file and does not name it.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static IReadOnlyList<Finding> AnalyzeFile(string file, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(rules);

        var walked = WalkDisk(file, project, null);

        return new RuleJudge(rules).Judge(walked);
    }

    /// <summary>
    /// Finds what the code of one C# file breaks of the rules, as
    /// <see cref="AnalyzeFile(string, ProjectContext, IReadOnlyList{RuleDefinition})" /> does, on the file's text the caller
    /// read earlier: the file is named, and its text is not read from disk.
    /// </summary>
    /// <remarks>
    /// The text is read as the file at the path, exactly as a file read from disk is: as a file, never as statements or one
    /// member on their own, with the four properties that read a file's name or folder written from the path and the
    /// project, and a syntax error refused as in a file. The file is never opened: what the disk holds now at the path, or
    /// whether it holds anything, does not change the answer. Nothing else is read: no other file of the folder and no
    /// project file. The paths of the rules are not applied.
    /// </remarks>
    /// <param name="file">The path of the file the text is the text of; it is not opened.</param>
    /// <param name="text">The text of the file, as the caller read it.</param>
    /// <param name="project">The file's project, as <see cref="ReadProject(string, IReadOnlyList{ProjectFileText})" /> read it; null when none is known.</param>
    /// <param name="rules">The rules to judge, all of them, whatever their enabled flag.</param>
    /// <returns>The same answer as <see cref="AnalyzeFile(string, ProjectContext, IReadOnlyList{RuleDefinition})" />: the file of a finding is the full path.</returns>
    /// <exception cref="ArgumentNullException">The file, the text or the rules are null.</exception>
    /// <exception cref="CodeReadException">The text has a syntax error; the message gives the place in the file and does not name it.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static IReadOnlyList<Finding> AnalyzeFile(string file, string text, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(rules);

        var walked = WalkCaptured(file, text, project, null);

        return new RuleJudge(rules).Judge(walked);
    }

    // what git holds is another version than the working folder: the rules judge it as code with no file, while the style
    // review names the file it is a version of; only a named file of a project is walked by the analysis of the review
    internal static WalkedFile WalkSource(FileToReview file, ProjectContext project, StyleFileReview review, SourceAnalysis analysis)
    {
        if(file.TextFromGit != null)
            return WalkText(FragmentSource(file.TextFromGit, project), review);

        if(file.IsNamedFile && file.TextFromWorkingFolder != null && FolderOf(project) != null)
            return analysis.WalkNamedFile(file, project, review);

        if(file.TextFromWorkingFolder != null)
            return WalkCaptured(file.ReadPath, file.TextFromWorkingFolder, project, review);

        return WalkDisk(file.ReadPath, project, review);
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

        var walked = WalkText(FragmentSource(code, null), null);

        return TrialJudge.Judge(walked, rule);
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
    /// does, with the file's project given by the caller.
    /// </summary>
    /// <remarks>
    /// The project is what the caller read, and the library does not check it against the disk; see
    /// <see cref="AnalyzeFile(string, ProjectContext, IReadOnlyList{RuleDefinition})" />. With no project folder, an artifact whose
    /// rule asks for the folder inside the project is not covered, and says so.
    /// </remarks>
    /// <param name="file">The path of the file.</param>
    /// <param name="project">The file's project, as <see cref="ReadProject(string, IReadOnlyList{ProjectFileText})" /> read it; null when none is known.</param>
    /// <param name="rule">The rule to try, whatever its enabled flag.</param>
    /// <returns>One verdict for each artifact of the rule's type, in the order the artifacts start in the code.</returns>
    /// <exception cref="ArgumentNullException">The file or the rule is null.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="CodeReadException">The file has a syntax error; the message gives the place in the file and does not name it.</exception>
    /// <exception cref="SdkNotFoundException">The .NET SDK was not found on this machine; it is an <see cref="InvalidOperationException" />.</exception>
    public static IReadOnlyList<ArtifactVerdict> JudgeFile(string file, ProjectContext project, RuleDefinition rule)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(rule);

        var walked = WalkDisk(file, project, null);

        return TrialJudge.Judge(walked, rule);
    }

    private static string ExistingFile(string file)
    {
        var path = Path.GetFullPath(file);

        if(!File.Exists(path))
            throw new FileNotFoundException("The file does not exist.", path);

        return path;
    }

    private static ProjectSource FragmentSource(string code, ProjectContext project)
    {
        var source = SourceOf(Array.Empty<string>(), code, GlobalUsingsOf(project));

        source.FragmentKind = FragmentSyntax.KindOf(code);

        return source;
    }

    private static WalkedFile WalkDisk(string file, ProjectContext project, StyleFileReview review)
    {
        var path = ExistingFile(file);

        return WalkNamed(DiskSource(path, project), path, FolderOf(project), review);
    }

    private static ProjectSource DiskSource(string path, ProjectContext project)
    {
        return SourceOf(new string[] { path }, null, GlobalUsingsOf(project));
    }

    private static WalkedFile WalkCaptured(string file, string text, ProjectContext project, StyleFileReview review)
    {
        var path = Path.GetFullPath(file);

        return WalkNamed(CapturedSource(path, text, project), path, FolderOf(project), review);
    }

    internal static ProjectSource CapturedSource(string path, string text, ProjectContext project)
    {
        var source = SourceOf(Array.Empty<string>(), null, GlobalUsingsOf(project));

        source.CapturedFile = path;
        source.CapturedText = text;

        return source;
    }

    private static WalkedFile WalkText(ProjectSource source, StyleFileReview review)
    {
        using(var analysis = new ProjectAnalysis(source))
        {
            var model = analysis.ModelOf(analysis.FragmentFile);
            var walked = FileWalking.Walk(model, new FileWalk { Path = null, NamedPath = null, JoinsConstFields = false });

            CheckStyle(model, review);

            return walked;
        }
    }

    private static WalkedFile WalkNamed(ProjectSource source, string path, string projectFolder, StyleFileReview review)
    {
        using(var analysis = new ProjectAnalysis(source))
        {
            return WalkModel(analysis.ModelOf(path), path, projectFolder, review);
        }
    }

    internal static WalkedFile WalkModel(SemanticModel model, string path, string projectFolder, StyleFileReview review)
    {
        var walked = WalkFile(model, path, projectFolder);

        CheckStyle(model, review);

        return walked;
    }

    private static void CheckStyle(SemanticModel model, StyleFileReview review)
    {
        if(review == null)
            return;

        // only the text git holds is ever read as a script
        if(model.SyntaxTree.Options.Kind == SourceCodeKind.Script)
        {
            review.IsScript = true;

            return;
        }

        review.Findings = review.Reporter.ForFile(model, review);
    }

    private static WalkedFile WalkFile(SemanticModel model, string path, string projectFolder)
    {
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

    private static string FolderOf(ProjectContext project)
    {
        return project == null ? null : project.Folder;
    }

    private static FolderExclusions ExclusionsOf(ProjectContext project)
    {
        return project == null ? null : project.Exclusions;
    }

    private static IReadOnlyList<string> GlobalUsingsOf(ProjectContext project)
    {
        return project == null ? Array.Empty<string>() : project.Directives;
    }

    private static ProjectSource SourceOf(IReadOnlyList<string> files, string fragment, IReadOnlyList<string> globalUsings)
    {
        return new ProjectSource
        {
            Name = ProjectName,
            Files = files,
            Fragment = fragment,
            References = ReferenceAssemblies.Installed(),
            Symbols = Symbols,
            GlobalUsings = globalUsings
        };
    }
}