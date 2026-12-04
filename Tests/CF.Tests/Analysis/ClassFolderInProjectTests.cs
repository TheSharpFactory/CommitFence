using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using CF.Core.Findings;
using CF.Core.Rules;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks the folderInProject property of a class: the folder of its file counted from the folder of its project file.
/// </summary>
public sealed class ClassFolderInProjectTests
{
    private static string ProjectFile { get; } = "<Project Sdk=\"Microsoft.NET.Sdk\" />";

    private static string RequiresJsonContexts { get; } = /*lang=json,strict*/ """
        { "rules": [ { "id": "FP", "language": "csharp", "for": "class", "severity": "block", "title": "In the JsonContexts folder of the project", "require": { "folderInProject": "/JsonContexts" } } ] }
        """;

    private static string RequiresServicesJsonContexts { get; } = /*lang=json,strict*/ """
        { "rules": [ { "id": "FJ", "language": "csharp", "for": "class", "severity": "block", "title": "In the JsonContexts folder under Services", "require": { "folderInProject": "/Services/JsonContexts" } } ] }
        """;

    private static string ForbidsSubJsonContexts { get; } = /*lang=json,strict*/ """
        { "rules": [ { "id": "FS", "language": "csharp", "for": "class", "severity": "block", "title": "Not in Sub/JsonContexts", "where": { "folderInProject": "/Sub/JsonContexts" }, "forbid": true } ] }
        """;

    private static string ForbidsProjectFolder { get; } = /*lang=json,strict*/ """
        { "rules": [ { "id": "FR", "language": "csharp", "for": "class", "severity": "block", "title": "Not beside the project file", "where": { "folderInProject": "/" }, "forbid": true } ] }
        """;

    /// <summary>
    /// The JsonContexts folder of a project satisfies the rule and a JsonContexts folder deeper in the project does not, a
    /// class beside the project file has the folder /, and a class in a folder with no project file has no value and is not
    /// judged.
    /// </summary>
    [Fact]
    public void AClassIsJudgedByItsFolderInsideTheProjectAndNotJudgedWithoutOne()
    {
        using(var folder = new TestFolder())
        {
            Write(folder, "P/P.csproj", ProjectFile);
            Write(folder, "P/JsonContexts/A.cs", ClassNamed("A"));
            Write(folder, "P/Sub/JsonContexts/B.cs", ClassNamed("B"));
            Write(folder, "P/C.cs", ClassNamed("C"));
            Write(folder, "Q/JsonContexts/D.cs", ClassNamed("D"));

            Assert.Equal(new string[] { "C.cs", "B.cs" }, FileNames(CodeAnalyzer.AnalyzeFolder(folder.Path, Rules(RequiresJsonContexts)).Findings));
            Assert.Equal(new string[] { "B.cs" }, FileNames(CodeAnalyzer.AnalyzeFolder(folder.Path, Rules(ForbidsSubJsonContexts)).Findings));
            Assert.Equal(new string[] { "C.cs" }, FileNames(CodeAnalyzer.AnalyzeFolder(folder.Path, Rules(ForbidsProjectFolder)).Findings));
        }
    }

    /// <summary>
    /// A project inside a project: the nearest project file decides.
    /// </summary>
    [Fact]
    public void TheNearestProjectFileDecides()
    {
        using(var folder = new TestFolder())
        {
            Write(folder, "P/P.csproj", ProjectFile);
            Write(folder, "P/Inner/Inner.csproj", ProjectFile);
            Write(folder, "P/Inner/JsonContexts/E.cs", ClassNamed("E"));
            Write(folder, "P/Inner/F.cs", ClassNamed("F"));

            var found = CodeAnalyzer.AnalyzeFolder(folder.Path, Rules(RequiresJsonContexts)).Findings;

            Assert.Equal(new string[] { "F.cs" }, FileNames(found));
        }
    }

    /// <summary>
    /// The library reads only the folder it is given: a project file above that folder is not looked for, so a class there has
    /// no folder inside a project.
    /// </summary>
    [Fact]
    public void AProjectFileAboveTheFolderGivenIsNotLookedFor()
    {
        using(var folder = new TestFolder())
        {
            Write(folder, "P/P.csproj", ProjectFile);
            Write(folder, "P/Sub/G.cs", ClassNamed("G"));

            var below = Path.Combine(folder.Path, "P", "Sub");

            Assert.Empty(CodeAnalyzer.AnalyzeFolder(below, Rules(RequiresJsonContexts)).Findings);
            Assert.Equal(new string[] { "G.cs" }, FileNames(CodeAnalyzer.AnalyzeFolder(Path.Combine(folder.Path, "P"), Rules(RequiresJsonContexts)).Findings));
        }
    }

    /// <summary>
    /// The folder given is below its project file: with the project folder the caller found, a class is judged by its folder
    /// inside that project; with none it is not judged; and a project file inside the folder given is nearer, so it wins.
    /// </summary>
    [Fact]
    public void AFolderIsJudgedByTheProjectFolderTheCallerGives()
    {
        using(var folder = new TestFolder())
        {
            Write(folder, "P/P.csproj", ProjectFile);
            Write(folder, "P/Services/JsonContexts/A.cs", ClassNamed("A"));
            Write(folder, "P/Services/Other/B.cs", ClassNamed("B"));

            var project = Path.Combine(folder.Path, "P");
            var services = Path.Combine(project, "Services");
            var rules = Rules(RequiresServicesJsonContexts);

            Assert.Equal(new string[] { "B.cs" }, FileNames(CodeAnalyzer.AnalyzeFolder(services, ProjectAt(project), null, rules).Findings));
            Assert.Empty(CodeAnalyzer.AnalyzeFolder(services, rules).Findings);
            Assert.Empty(CodeAnalyzer.AnalyzeFolder(services, null, null, rules).Findings);

            Write(folder, "P/Services/Inner/Inner.csproj", ProjectFile);
            Write(folder, "P/Services/Inner/C.cs", ClassNamed("C"));

            Assert.Equal(new string[] { "C.cs", "B.cs" }, FileNames(CodeAnalyzer.AnalyzeFolder(services, ProjectAt(project), null, rules).Findings));
            Assert.Equal(new string[] { "C.cs" }, FileNames(CodeAnalyzer.AnalyzeFolder(services, ProjectAt(project), null, Rules(ForbidsProjectFolder)).Findings));
        }
    }

    /// <summary>
    /// One file: with the project folder given the value is written, with none the rule gives no finding.
    /// </summary>
    [Fact]
    public void AFileIsJudgedByTheProjectFolderTheCallerGives()
    {
        using(var folder = new TestFolder())
        {
            var inside = Write(folder, "P/JsonContexts/A.cs", ClassNamed("A"));
            var outside = Write(folder, "P/Other/B.cs", ClassNamed("B"));
            var projectFolder = Path.Combine(folder.Path, "P");
            var rules = Rules(RequiresJsonContexts);

            Assert.Empty(CodeAnalyzer.AnalyzeFile(inside, ProjectAt(projectFolder), rules));
            Assert.Equal(outside, Assert.Single(CodeAnalyzer.AnalyzeFile(outside, ProjectAt(projectFolder), rules)).File);
            Assert.Empty(CodeAnalyzer.AnalyzeFile(outside, null, rules));
            Assert.Empty(CodeAnalyzer.AnalyzeFile(outside, rules));
        }
    }

    private static ProjectContext ProjectAt(string folder)
    {
        return new ProjectContext(folder, null, null, null);
    }

    private static IReadOnlyList<RuleDefinition> Rules(string settings)
    {
        return RulesFixture.Parse(settings).ActiveRules;
    }

    private static List<string> FileNames(IReadOnlyList<Finding> findings)
    {
        var names = new List<string>();

        foreach(var finding in findings)
        {
            names.Add(Path.GetFileName(finding.File));
        }

        return names;
    }

    private static string ClassNamed(string name)
    {
        return "namespace Sample;\n\npublic class " + name + "\n{\n}\n";
    }

    private static string Write(TestFolder folder, string relative, string text)
    {
        var path = Path.GetFullPath(Path.Combine(folder.Path, relative));

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);

        return path;
    }
}