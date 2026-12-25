using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using CF.Analysis.Build;
using CF.Analysis.Style;
using CF.Core.Code;
using CF.Core.Rules;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The places are the ones the SDK reports for IDE0160 and IDE0161. The projects are texts of files that do not exist, and
/// asking for the SDK's list fails the test: the version of the language comes from the texts given and nothing else.
/// </summary>
public sealed class NamespaceDeclarationsTests
{
    private static string Folder { get; } = Path.Combine(TestPaths.Temp, "work", "App");

    private static string Modern { get; } = "<TargetFramework>net11.0</TargetFramework>";

    /// <summary>
    /// The only namespace of a file is marked at its name when the preference carries a severity to show, and from the
    /// keyword to the name otherwise; a change reaches it only through those lines.
    /// </summary>
    /// <param name="text">The file.</param>
    /// <param name="name">The place of the name.</param>
    /// <param name="header">The place of the keyword and the name.</param>
    [Theory]
    [InlineData("namespace A\n{\n    class B { }\n}\n", "1:11-1:12", "1:1-1:12")]
    [InlineData("namespace A.B { class C { } }\n", "1:11-1:14", "1:1-1:14")]
    [InlineData("using System;\n\n[assembly: CLSCompliant(false)]\n\nnamespace A\n{\n    using System.IO;\n}\n", "5:11-5:12", "5:1-5:12")]
    [InlineData("#line 90 \"other.cs\"\r\n// note\r\n/* a */ namespace A\r\n    .B\r\n{\r\n}\r\n", "3:19-4:7", "3:9-4:7")]
    public void ABlockNamespaceThatCanBeFileScopedIsMarked(string text, string name, string header)
    {
        var project = Read(Project(Modern));

        Assert.Equal(name + " in " + header, Told(text, Option(StylePreference.FileScopedNamespace, true), project));
        Assert.Equal(header + " in " + header, Told(text, Option(StylePreference.FileScopedNamespace, false), project));
        Assert.Equal("", Told(text, Option(StylePreference.BlockScopedNamespace, true), project));
    }

    /// <summary>
    /// The other way the semicolon belongs to the header, and no version of the language is needed: braces always work.
    /// </summary>
    [Fact]
    public void AFileScopedNamespaceIsMarkedWhenBracesAreAskedFor()
    {
        var text = "using System;\n\n[assembly: CLSCompliant(false)]\n\nnamespace A.B;\n\nclass C { }\n";

        Assert.Equal("5:11-5:14 in 5:1-5:15", Told(text, Option(StylePreference.BlockScopedNamespace, true), null));
        Assert.Equal("5:1-5:15 in 5:1-5:15", Told(text, Option(StylePreference.BlockScopedNamespace, false), null));
        Assert.Equal("", Told(text, Option(StylePreference.FileScopedNamespace, true), Read(Project(Modern))));
    }

    /// <summary>
    /// A file-scoped namespace has to be the only one of its file, with no type or statement outside it.
    /// </summary>
    /// <param name="text">The file.</param>
    [Theory]
    [InlineData("namespace A\n{\n    namespace B\n    {\n    }\n}\n")]
    [InlineData("namespace A\n{\n    class C { }\n\n    namespace B\n    {\n    }\n}\n")]
    [InlineData("namespace A\n{\n}\n\nnamespace B\n{\n}\n")]
    [InlineData("namespace A\n{\n}\n\nclass C { }\n")]
    [InlineData("System.Console.WriteLine();\n\nnamespace A\n{\n}\n")]
    [InlineData("namespace A\n{\n    class C { }\n")]
    [InlineData("// namespace A { }\nclass C { string text = \"namespace A { }\"; }\n")]
    public void ANamespaceThatCannotBeFileScopedIsLeftAlone(string text)
    {
        Assert.Equal("", Told(text, Option(StylePreference.FileScopedNamespace, true), Read(Project(Modern))));
    }

    /// <summary>
    /// The version a project names wins over the one its target framework brings; with several target frameworks the oldest
    /// counts, and one that cannot be told leaves none.
    /// </summary>
    /// <param name="properties">The properties of the project.</param>
    /// <param name="expected">The version, or nothing when none is proven.</param>
    [Theory]
    [InlineData("<TargetFramework>net6.0</TargetFramework>", "10.0")]
    [InlineData("<TargetFramework>net11.0-windows</TargetFramework><LangVersion></LangVersion>", "15.0")]
    [InlineData("<TargetFramework>net5.0</TargetFramework>", "9.0")]
    [InlineData("<TargetFramework>netstandard2.0</TargetFramework>", "")]
    [InlineData("<TargetFramework>net48</TargetFramework>", "")]
    [InlineData("<TargetFramework>net48</TargetFramework><LangVersion>10</LangVersion>", "10.0")]
    [InlineData("<TargetFramework>net11.0</TargetFramework><LangVersion>9.0</LangVersion>", "9.0")]
    [InlineData("<TargetFramework>net11.0</TargetFramework><LangVersion>7.3</LangVersion>", "7.3")]
    [InlineData("<TargetFramework>net11.0</TargetFramework><LangVersion>newest</LangVersion>", "")]
    [InlineData("<TargetFramework>net11.0</TargetFramework><LangVersion>$(TeamVersion)</LangVersion>", "")]
    [InlineData("<TargetFramework>net11.0</TargetFramework><LangVersion Condition=\"'$(Configuration)' == 'Debug'\">9</LangVersion>", "")]
    [InlineData("<TargetFramework>$(TeamFramework)</TargetFramework>", "")]
    [InlineData("<TargetFrameworks>net8.0;net6.0</TargetFrameworks>", "10.0")]
    [InlineData("<TargetFrameworks>net8.0;net48</TargetFrameworks>", "")]
    [InlineData("<TargetFrameworks>net8.0;net48</TargetFrameworks><LangVersion>12</LangVersion>", "12.0")]
    [InlineData("<TargetFrameworks>net8.0;net48</TargetFrameworks><LangVersion Condition=\"'$(TargetFramework)' == 'net48'\">9</LangVersion>", "9.0")]
    public void AProjectProvesTheOldestVersionItIsBuiltWith(string properties, string expected)
    {
        Assert.Equal(expected, Proven(Project(properties)));
    }

    /// <summary>
    /// The later file wins, as in the build: the project over Directory.Build.props, Directory.Build.targets over both.
    /// Two projects in one folder give the older version of the two.
    /// </summary>
    [Fact]
    public void TheVersionIsReadThroughTheFilesOfTheBuildInOrder()
    {
        var props = Shared("Directory.Build.props", Modern + "<LangVersion>9</LangVersion>");
        var targets = Shared("Directory.Build.targets", "<LangVersion>8</LangVersion>");
        var other = new ProjectFileText(Path.Combine(Folder, "Other.csproj"), Project("<LangVersion>12</LangVersion>").Text);

        Assert.Equal("9.0", Proven(props, Project("")));
        Assert.Equal("13.0", Proven(props, Project("<LangVersion>13</LangVersion>")));
        Assert.Equal("15.0", Proven(props, Project("<LangVersion />")));
        Assert.Equal("8.0", Proven(props, Project("<LangVersion>13</LangVersion>"), targets));
        Assert.Equal("12.0", Proven(Project("<LangVersion>13</LangVersion>"), other));
    }

    /// <summary>
    /// A file that is not read could set another version, so nothing is proven: one that is imported, one that is broken,
    /// Directory.Build.targets under a switch that cannot be told, a project of an SDK that is not known or of none.
    /// </summary>
    [Fact]
    public void AFileThatIsNotReadLeavesTheVersionUnproven()
    {
        var project = Project(Modern + "<LangVersion>12</LangVersion>");
        var importing = "<Project><Import Project=\"../Directory.Build.props\" /></Project>";
        var switched = Project(Modern + "<ImportDirectoryBuildTargets>$(TeamSwitch)</ImportDirectoryBuildTargets>");

        Assert.Equal("12.0", Proven(project));
        Assert.Equal("", Proven(project, new ProjectFileText(Path.Combine(Folder, "Directory.Build.props"), importing)));
        Assert.Equal("", Proven(project, new ProjectFileText(Path.Combine(Folder, "Broken.csproj"), "<Project>")));
        Assert.Equal("", Proven(switched, Shared("Directory.Build.targets", "")));
        Assert.Equal("", Proven(new ProjectFileText(project.Path, project.Text.Replace("Microsoft.NET.Sdk", "Team.Sdk", StringComparison.Ordinal))));
        Assert.Equal("", Proven(new ProjectFileText(project.Path, project.Text.Replace(" Sdk=\"Microsoft.NET.Sdk\"", "", StringComparison.Ordinal))));
        Assert.Equal("", Proven(Shared("Directory.Build.props", Modern)));
    }

    /// <summary>
    /// An import the build is known to leave out hides nothing, whether its own condition is false or its file is not read; one
    /// that is made, or may be, still leaves the version unproven.
    /// </summary>
    [Fact]
    public void AnImportThatIsNotMadeLeavesTheVersionProven()
    {
        var off = Importing("'$(TargetFramework)' == 'net48'");
        var made = Importing("'$(TargetFramework)' == 'net11.0'");
        var undecided = Importing("'$(TeamSwitch)' == 'true'");
        var targets = new ProjectFileText(Path.Combine(Folder, "Directory.Build.targets"), "<Project><Import Project=\"team.targets\" /></Project>");

        Assert.Equal("1:11-1:12 in 1:1-1:12", ToldIn(Read(off)));
        Assert.Equal("", ToldIn(Read(made)));
        Assert.Equal("", ToldIn(Read(undecided)));
        Assert.Equal("15.0", Proven(Project(Modern + "<ImportDirectoryBuildTargets>false</ImportDirectoryBuildTargets>"), targets));
        Assert.Equal("", Proven(Project(Modern), targets));
    }

    /// <summary>
    /// DirectoryBuildTargetsPath names a file the build imports in place of Directory.Build.targets, which could set an older
    /// version: nothing is proven when the props and the project leave it set, or maybe set, whether or not there is a
    /// Directory.Build.targets, unless the import is switched off.
    /// </summary>
    /// <param name="shared">The properties of Directory.Build.props.</param>
    /// <param name="properties">The properties of the project, after its target framework.</param>
    /// <param name="expected">The version, or nothing when none is proven.</param>
    [Theory]
    [InlineData("", "<DirectoryBuildTargetsPath>team.targets</DirectoryBuildTargetsPath>", "")]
    [InlineData("<DirectoryBuildTargetsPath>$(TeamFolder)team.targets</DirectoryBuildTargetsPath>", "", "")]
    [InlineData("", "<DirectoryBuildTargetsPath Condition=\"'$(TeamSwitch)' == 'true'\">team.targets</DirectoryBuildTargetsPath>", "")]
    [InlineData("<ImportDirectoryBuildTargets>$(TeamSwitch)</ImportDirectoryBuildTargets>", "<DirectoryBuildTargetsPath>team.targets</DirectoryBuildTargetsPath>", "")]
    [InlineData("<ImportDirectoryBuildTargets>false</ImportDirectoryBuildTargets>", "<DirectoryBuildTargetsPath>team.targets</DirectoryBuildTargetsPath>", "10.0")]
    [InlineData("<DirectoryBuildTargetsPath>team.targets</DirectoryBuildTargetsPath>", "<DirectoryBuildTargetsPath />", "10.0")]
    [InlineData("", "<DirectoryBuildTargetsPath Condition=\"'$(TargetFramework)' == 'net48'\">team.targets</DirectoryBuildTargetsPath>", "10.0")]
    [InlineData("", "", "10.0")]
    public void ACustomTargetsFileLeavesTheVersionUnproven(string shared, string properties, string expected)
    {
        var props = Shared("Directory.Build.props", shared);
        var project = Project("<TargetFramework>net6.0</TargetFramework>" + properties);
        // the path is read before this file is, so setting it here changes nothing
        var targets = Shared("Directory.Build.targets", "<DirectoryBuildTargetsPath>late.targets</DirectoryBuildTargetsPath>");

        Assert.Equal(expected, Proven(props, project));
        Assert.Equal(expected, Proven(props, project, targets));
        Assert.Equal(expected.Length == 0 ? "" : "1:11-1:12 in 1:1-1:12", ToldIn(Read(props, project)));
    }

    /// <summary>
    /// The build also imports the file CustomBeforeDirectoryBuildTargets names, as the project leaves it, and the one
    /// CustomAfterDirectoryBuildTargets names, as Directory.Build.targets leaves it, even where that file is switched off.
    /// </summary>
    /// <param name="properties">The properties of the project, after its target framework.</param>
    /// <param name="late">The properties of Directory.Build.targets.</param>
    /// <param name="expected">The version, or nothing when none is proven.</param>
    [Theory]
    [InlineData("<ImportDirectoryBuildTargets>false</ImportDirectoryBuildTargets><CustomBeforeDirectoryBuildTargets>team.targets</CustomBeforeDirectoryBuildTargets>", "", "")]
    [InlineData("<ImportDirectoryBuildTargets>false</ImportDirectoryBuildTargets><CustomAfterDirectoryBuildTargets>$(TeamFile)</CustomAfterDirectoryBuildTargets>", "", "")]
    [InlineData("<CustomBeforeDirectoryBuildTargets>team.targets</CustomBeforeDirectoryBuildTargets>", "<CustomBeforeDirectoryBuildTargets />", "")]
    [InlineData("", "<CustomAfterDirectoryBuildTargets>team.targets</CustomAfterDirectoryBuildTargets>", "")]
    [InlineData("", "<CustomBeforeDirectoryBuildTargets>late.targets</CustomBeforeDirectoryBuildTargets>", "10.0")]
    [InlineData("<CustomAfterDirectoryBuildTargets>team.targets</CustomAfterDirectoryBuildTargets>", "<CustomAfterDirectoryBuildTargets />", "10.0")]
    [InlineData("<CustomBeforeDirectoryBuildTargets Condition=\"'$(TargetFramework)' == 'net48'\">team.targets</CustomBeforeDirectoryBuildTargets>", "", "10.0")]
    public void AFileImportedAroundTheTargetsLeavesTheVersionUnproven(string properties, string late, string expected)
    {
        var project = Project("<TargetFramework>net6.0</TargetFramework>" + properties);
        var targets = Shared("Directory.Build.targets", late);

        Assert.Equal(expected, Proven(project, targets));
        Assert.Equal(expected.Length == 0 ? "" : "1:11-1:12 in 1:1-1:12", ToldIn(Read(project, targets)));
    }

    /// <summary>
    /// A file-scoped namespace is asked for from C# 10 on, by number or by a word for the newest version, and not where the
    /// version is older or unknown. Leaving folders out of a review keeps what is known.
    /// </summary>
    [Fact]
    public void AFileScopedNamespaceIsAskedForOnlyWhereTheLanguageHasIt()
    {
        var old = "<TargetFramework>net48</TargetFramework>";

        foreach(var version in new string[] { "10", "latest", "latestMajor", "Preview" })
        {
            Assert.Equal("1:11-1:12 in 1:1-1:12", ToldIn(Read(Project(old + "<LangVersion>" + version + "</LangVersion>"))));
        }

        Assert.Equal("", ToldIn(Read(Project(Modern + "<LangVersion>9</LangVersion>"))));
        Assert.Equal("", ToldIn(Read(Project(old))));
        Assert.Equal("", ToldIn(null));

        var trimmed = Read(Project(Modern)).WithExclusions(new FolderExclusions(Folder, new string[] { "out" }));

        Assert.Equal(new Version(15, 0), trimmed.LanguageVersion);
        Assert.NotNull(trimmed.Exclusions);
    }

    private static string ToldIn(ProjectContext project)
    {
        return Told("namespace A\n{\n}\n", Option(StylePreference.FileScopedNamespace, true), project);
    }

    private static string Told(string text, StyleOption option, ProjectContext project)
    {
        var tree = CSharpSyntaxTree.ParseText(text, cancellationToken: TestContext.Current.CancellationToken);
        var told = new List<string>();

        foreach(var match in NamespaceDeclarations.Find(tree, option, project))
        {
            told.Add(Written(match.Location) + " in " + Written(match.Reach));
        }

        return string.Join("; ", told);
    }

    private static string Written(SourceSpan span)
    {
        return span.StartLine + ":" + span.StartColumn + "-" + span.EndLine + ":" + span.EndColumn;
    }

    private static StyleOption Option(StylePreference choice, bool hasVisibleSuffix)
    {
        return new StyleOption { Choice = choice, HasVisibleSuffix = hasVisibleSuffix };
    }

    private static string Proven(params ProjectFileText[] files)
    {
        var version = Read(files).LanguageVersion;

        return version == null ? "" : version.ToString();
    }

    private static ProjectContext Read(params ProjectFileText[] files)
    {
        return BuildUsings.Read(Folder, files, NoSdk);
    }

    private static SdkUsingList NoSdk()
    {
        throw new InvalidOperationException("The SDK's list is not needed for the version of the language.");
    }

    private static ProjectFileText Project(string properties)
    {
        return new ProjectFileText(Path.Combine(Folder, "App.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup>" + properties + "</PropertyGroup></Project>");
    }

    private static ProjectFileText Importing(string condition)
    {
        var project = Project(Modern);
        var import = "<Import Project=\"team.props\" Condition=\"" + condition + "\" />";

        return new ProjectFileText(project.Path, project.Text.Replace("</Project>", import + "</Project>", StringComparison.Ordinal));
    }

    private static ProjectFileText Shared(string name, string properties)
    {
        return new ProjectFileText(Path.Combine(TestPaths.Temp, "work", name), "<Project><PropertyGroup>" + properties + "</PropertyGroup></Project>");
    }
}