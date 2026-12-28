using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using CF.Core.Code;
using CF.Core.Rules;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks that the analysis of a folder leaves out the folders its project's exclusions name: their files are never read,
/// and with no exclusions the walk reads what it always read.
/// </summary>
public sealed class ExcludedSourceFolderTests
{
    private static string NoClass { get; } = /*lang=json,strict*/ """
        { "rules": [ { "id": "NC", "language": "csharp", "for": "class", "severity": "block", "title": "Every class breaks this", "require": { "name": "Nothing" } } ] }
        """;

    private static readonly string[] _builtInFolders = new string[] { ".git", "bin", "obj" };

    /// <summary>
    /// A literal pattern leaves out its folder and every folder under it, and not a sibling whose name only starts the same,
    /// whether the review is of the repository's top folder or of a folder below it.
    /// </summary>
    [Fact]
    public void ALiteralPatternLeavesOutItsFolderAndNotASamePrefixSibling()
    {
        using(var folder = new TestFolder())
        {
            WriteClass(folder.Path, "src/A.cs");
            WriteClass(folder.Path, "src/Generated/B.cs");
            WriteClass(folder.Path, "src/Generated/Deep/C.cs");
            WriteClass(folder.Path, "src/GeneratedCode/D.cs");

            var project = Excluding(folder.Path, "src/Generated");
            var rules = RulesFixture.Parse(NoClass).ActiveRules;

            var whole = CodeAnalyzer.AnalyzeFolder(folder.Path, project, null, rules);
            var below = CodeAnalyzer.AnalyzeFolder(Path.Combine(folder.Path, "src"), project, null, rules);

            var expected = new string[] { "src/A.cs", "src/GeneratedCode/D.cs" };

            Assert.Equal(expected, Relative(folder.Path, whole.FilesRead));
            Assert.Equal(expected, Relative(folder.Path, below.FilesRead));
            Assert.Equal(2, whole.Findings.Count);
        }
    }

    /// <summary>
    /// A pattern that starts with **/ leaves out a folder of that name at every depth, the repository's top included, and
    /// not a folder whose name only starts the same.
    /// </summary>
    [Fact]
    public void ARecursivePatternLeavesOutTheFolderAtEveryDepth()
    {
        using(var folder = new TestFolder())
        {
            WriteClass(folder.Path, "Generated/X.cs");
            WriteClass(folder.Path, "app/Generated/Y.cs");
            WriteClass(folder.Path, "app/core/Generated/Z.cs");
            WriteClass(folder.Path, "app/Keep.cs");
            WriteClass(folder.Path, "app/GeneratedNot/W.cs");

            var project = Excluding(folder.Path, "**/Generated");
            var rules = RulesFixture.Parse(NoClass).ActiveRules;

            var analysis = CodeAnalyzer.AnalyzeFolder(folder.Path, project, null, rules);

            Assert.Equal(new string[] { "app/GeneratedNot/W.cs", "app/Keep.cs" }, Relative(folder.Path, analysis.FilesRead));
        }
    }

    /// <summary>
    /// Code that does not parse, a project file and a shared build file that are not well-formed XML, all in a folder left
    /// out, are never read: the review succeeds with no note, where without the exclusion the code stops it.
    /// </summary>
    [Fact]
    public void BrokenCodeAndBrokenProjectFilesInAnExcludedFolderAreNotRead()
    {
        using(var folder = new TestFolder())
        {
            WriteClass(folder.Path, "Good.cs");
            Write(folder.Path, "Generated/Broken.cs", "public class Broken {");
            Write(folder.Path, "Generated/Broken.csproj", "<Project");
            Write(folder.Path, "Generated/Directory.Build.props", "<Project");

            var project = Excluding(folder.Path, "Generated");
            var rules = RulesFixture.Parse(NoClass).ActiveRules;

            var analysis = CodeAnalyzer.AnalyzeFolder(folder.Path, project, null, rules);

            Assert.Equal(new string[] { "Good.cs" }, Relative(folder.Path, analysis.FilesRead));
            Assert.Single(analysis.Findings);
            Assert.Empty(analysis.Notes);
            Assert.NotNull(ReadFailure(folder.Path, rules));
        }
    }

    /// <summary>
    /// A project file that is not well-formed XML in a folder left out gives no note, where read it gives one.
    /// </summary>
    [Fact]
    public void ABrokenProjectFileInAnExcludedFolderGivesNoNote()
    {
        using(var folder = new TestFolder())
        {
            WriteClass(folder.Path, "Good.cs");
            WriteClass(folder.Path, "Generated/Made.cs");
            Write(folder.Path, "Generated/Made.csproj", "<Project");

            var rules = RulesFixture.Parse(NoClass).ActiveRules;

            var excluded = CodeAnalyzer.AnalyzeFolder(folder.Path, Excluding(folder.Path, "Generated"), null, rules);
            var read = CodeAnalyzer.AnalyzeFolder(folder.Path, rules);

            Assert.Empty(excluded.Notes);
            Assert.Equal(new string[] { "Good.cs" }, Relative(folder.Path, excluded.FilesRead));
            Assert.NotEmpty(read.Notes);
            Assert.Equal(new string[] { "Generated/Made.cs", "Good.cs" }, Relative(folder.Path, read.FilesRead));
        }
    }

    /// <summary>
    /// When the folder given is itself left out, or every folder that holds code is, nothing is read, nothing is found and
    /// no error comes of it.
    /// </summary>
    [Fact]
    public void WhenEverythingIsLeftOutNothingIsReadAndNothingFails()
    {
        using(var folder = new TestFolder())
        {
            WriteClass(folder.Path, "src/Generated/B.cs");
            WriteClass(folder.Path, "tools/T.cs");

            var rules = RulesFixture.Parse(NoClass).ActiveRules;
            var target = Path.Combine(folder.Path, "src", "Generated");

            var itself = CodeAnalyzer.AnalyzeFolder(target, Excluding(folder.Path, "src/Generated"), null, rules);
            var all = CodeAnalyzer.AnalyzeFolder(folder.Path, Excluding(folder.Path, "src", "tools"), null, rules);

            Assert.Empty(itself.FilesRead);
            Assert.Empty(itself.Findings);
            Assert.Empty(itself.Notes);
            Assert.Empty(all.FilesRead);
            Assert.Empty(all.Findings);
            Assert.Empty(all.Notes);
        }
    }

    /// <summary>
    /// With no exclusions, null or no pattern at all, the walk reads what it always read, and still leaves out the folders
    /// named .git, bin and obj; the copy keeps the project's folder, files, directives and notes, and the project it was made from
    /// still leaves nothing out.
    /// </summary>
    [Fact]
    public void NoExclusionsReadWhatTheWalkAlwaysRead()
    {
        using(var folder = new TestFolder())
        {
            WriteClass(folder.Path, "A.cs");
            WriteClass(folder.Path, "Generated/B.cs");
            WriteClass(folder.Path, "bin/Built.cs");
            WriteClass(folder.Path, "Lib/obj/Made.cs");

            var rules = RulesFixture.Parse(NoClass).ActiveRules;
            var original = new ProjectContext(folder.Path, null, new string[] { "global using System;" }, null);
            var none = original.WithExclusions(null);
            var empty = original.WithExclusions(new FolderExclusions(folder.Path, Array.Empty<string>()));

            var expected = new string[] { "A.cs", "Generated/B.cs" };

            Assert.Equal(expected, Relative(folder.Path, CodeAnalyzer.AnalyzeFolder(folder.Path, rules).FilesRead));
            Assert.Equal(expected, Relative(folder.Path, CodeAnalyzer.AnalyzeFolder(folder.Path, none, null, rules).FilesRead));
            Assert.Equal(expected, Relative(folder.Path, CodeAnalyzer.AnalyzeFolder(folder.Path, empty, null, rules).FilesRead));
            Assert.Null(original.Exclusions);
            Assert.Same(original.Folder, empty.Folder);
            Assert.Same(original.Files, empty.Files);
            Assert.Same(original.Directives, empty.Directives);
            Assert.Same(original.Notes, empty.Notes);
        }
    }

    /// <summary>
    /// Folders named .git, bin and obj are left out at every depth with no settings at all: code and project files in them
    /// that cannot be read do no harm. A folder whose name only starts the same is read, and one spelled in capitals is read
    /// only where the file system tells the two names apart.
    /// </summary>
    [Fact]
    public void BuiltInFoldersAreLeftOutAtEveryDepthWithoutSettings()
    {
        using(var folder = new TestFolder())
        {
            var expected = new List<string> { ".github/D.cs", "A.cs", "binary/B.cs", "objects/C.cs" };

            if(!OperatingSystem.IsWindows())
                expected.Insert(2, "Upper/OBJ/Capital.cs");

            WriteClass(folder.Path, ".github/D.cs");
            WriteClass(folder.Path, "A.cs");
            WriteClass(folder.Path, "Upper/OBJ/Capital.cs");
            WriteClass(folder.Path, "binary/B.cs");
            WriteClass(folder.Path, "objects/C.cs");

            foreach(var name in _builtInFolders)
            {
                Write(folder.Path, name + "/Broken.cs", "public class Broken {");
                Write(folder.Path, "Lib/Deep/" + name + "/Broken.cs", "public class Broken {");
                Write(folder.Path, "Lib/Deep/" + name + "/Broken.csproj", "<Project");
            }

            var analysis = CodeAnalyzer.AnalyzeFolder(folder.Path, RulesFixture.Parse(NoClass).ActiveRules);

            Assert.Equal(expected, Relative(folder.Path, analysis.FilesRead));
            Assert.Equal(expected.Count, analysis.Findings.Count);
            Assert.Empty(analysis.Notes);
        }
    }

    /// <summary>
    /// A review started inside a built-in folder of a repository reads nothing, also with no pattern saved. The names of the
    /// repository's top folder and of the folders above it leave nothing out, nor do they when no repository is known.
    /// </summary>
    [Fact]
    public void ABuiltInFolderIsLeftOutBelowTheRepositoryOnly()
    {
        using(var folder = new TestFolder())
        {
            var repository = Path.Combine(folder.Path, "obj", "bin");
            var source = Path.Combine(repository, "src");
            var rules = RulesFixture.Parse(NoClass).ActiveRules;
            var expected = new string[] { "src/A.cs" };

            WriteClass(repository, "src/A.cs");

            foreach(var name in _builtInFolders)
            {
                var selected = Path.Combine(source, name);

                WriteClass(selected, "Deep/Made.cs");

                Assert.Empty(CodeAnalyzer.AnalyzeFolder(selected, Excluding(repository), null, rules).FilesRead);
                Assert.Empty(CodeAnalyzer.AnalyzeFolder(Path.Combine(selected, "Deep"), Excluding(repository), null, rules).FilesRead);
            }

            Assert.Equal(expected, Relative(repository, CodeAnalyzer.AnalyzeFolder(repository, Excluding(repository), null, rules).FilesRead));
            Assert.Equal(expected, Relative(repository, CodeAnalyzer.AnalyzeFolder(source, Excluding(repository), null, rules).FilesRead));
            Assert.Equal(expected, Relative(repository, CodeAnalyzer.AnalyzeFolder(repository, rules).FilesRead));
        }
    }

    private static CodeReadException ReadFailure(string folder, IReadOnlyList<RuleDefinition> rules)
    {
        try
        {
            CodeAnalyzer.AnalyzeFolder(folder, rules);
        }
        catch(CodeReadException exception)
        {
            return exception;
        }

        return null;
    }

    private static ProjectContext Excluding(string repository, params string[] patterns)
    {
        var exclusions = new FolderExclusions(repository, patterns);

        return new ProjectContext(null, null, null, null).WithExclusions(exclusions);
    }

    private static List<string> Relative(string root, IReadOnlyList<string> paths)
    {
        var relative = new List<string>();

        foreach(var path in paths)
        {
            relative.Add(Path.GetRelativePath(root, path).Replace('\\', '/'));
        }

        return relative;
    }

    private static void WriteClass(string root, string relative)
    {
        var name = Path.GetFileNameWithoutExtension(relative);

        Write(root, relative, "namespace Sample;\n\npublic class " + name + "\n{\n}\n");
    }

    private static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);
    }
}