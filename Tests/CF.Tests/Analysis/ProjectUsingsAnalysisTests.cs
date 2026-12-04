using System;
using System.IO;
using CF.Analysis;
using CF.Core.Rules;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks that the code of a project is read with the usings its build adds, through every way the library reads code.
/// </summary>
public sealed class ProjectUsingsAnalysisTests
{
    private static string ForbidsClock { get; } = /*lang=json,strict*/ """
        { "rules": [ { "id": "CLOCK", "language": "csharp", "for": "usage", "severity": "block", "title": "Read the clock through a service", "where": { "target": "System.DateTime.Now" }, "forbid": true } ] }
        """;

    private static string DotnetNewProject { get; } = "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <ImplicitUsings>enable</ImplicitUsings>\n  </PropertyGroup>\n</Project>\n";

    private static string Invoice { get; } = "namespace Billing;\n\npublic class Invoice\n{\n    public DateTime Issued { get; } = DateTime.Now;\n}\n";

    /// <summary>
    /// In a project as dotnet new writes it, a file that writes DateTime.Now with no using of its own breaks a rule on
    /// System.DateTime.Now, read as a folder, as a file and as the text git holds; read with no project, it does not resolve.
    /// </summary>
    [Fact]
    public void TheCodeOfADotnetNewProjectIsReadWithTheUsingsTheSdkAdds()
    {
        using(var folder = new TestFolder())
        {
            var projectFolder = Path.Combine(folder.Path, "Billing");
            var projectFile = Write(projectFolder, "Billing.csproj", DotnetNewProject);
            var invoice = Write(projectFolder, "Invoice.cs", Invoice);
            var rules = RulesFixture.Parse(ForbidsClock).ActiveRules;
            var project = CodeAnalyzer.ReadProject(projectFolder, new ProjectFileText[] { new ProjectFileText(projectFile, DotnetNewProject) });

            var whole = CodeAnalyzer.AnalyzeFolder(folder.Path, rules);

            Assert.Equal(5, Assert.Single(whole.Findings).Line);
            Assert.Equal(new string[] { invoice }, whole.FilesRead);
            Assert.Empty(whole.Notes);
            Assert.Equal(5, Assert.Single(CodeAnalyzer.AnalyzeFile(invoice, project, rules)).Line);
            Assert.Equal(5, Assert.Single(CodeAnalyzer.AnalyzeFragment(Invoice, project, rules)).Line);
            Assert.Empty(CodeAnalyzer.AnalyzeFile(invoice, rules));
        }
    }

    /// <summary>
    /// Two projects whose builds add different usings are not read with one another's: the larger group of files is read
    /// together, and the file of the other project is not among the files the reading of the folder takes in, for the
    /// caller to judge on its own.
    /// </summary>
    [Fact]
    public void AFileWhoseProjectAddsOtherUsingsIsLeftForTheCaller()
    {
        using(var folder = new TestFolder())
        {
            Write(Path.Combine(folder.Path, "A"), "A.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><Using Include=\"System\" Alias=\"Clock\" /></ItemGroup></Project>");
            Write(Path.Combine(folder.Path, "A"), "Stamp.cs", "namespace A;\n\npublic class Stamp\n{\n    public object Now()\n    {\n        return Clock.DateTime.Now;\n    }\n}\n");
            Write(Path.Combine(folder.Path, "B"), "B.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />");
            Write(Path.Combine(folder.Path, "B"), "Clock.cs", "namespace Clock;\n\npublic static class DateTime\n{\n    public static int Now\n    {\n        get { return 0; }\n    }\n}\n");

            var reader = Write(Path.Combine(folder.Path, "B"), "Reader.cs", "namespace B;\n\npublic class Reader\n{\n    public int Read()\n    {\n        return Clock.DateTime.Now;\n    }\n}\n");
            var whole = CodeAnalyzer.AnalyzeFolder(folder.Path, RulesFixture.Parse(ForbidsClock).ActiveRules);

            Assert.Empty(whole.Findings);
            Assert.Equal(2, whole.FilesRead.Count);
            Assert.Contains(reader, whole.FilesRead);
        }
    }

    /// <summary>
    /// A test project whose own Using names a namespace that exists nowhere in what is read is read with the project it tests:
    /// that using is left out, both projects add the same usings of the SDK, and the files of both are read in one
    /// compilation.
    /// </summary>
    [Fact]
    public void ATestProjectIsReadTogetherWithTheProjectItTests()
    {
        using(var folder = new TestFolder())
        {
            var app = Path.Combine(folder.Path, "Billing");
            var tests = Path.Combine(folder.Path, "Billing.Tests");

            Write(app, "Billing.csproj", DotnetNewProject);
            Write(tests, "Billing.Tests.csproj", DotnetNewProject.Replace("</Project>", "  <ItemGroup>\n    <Using Include=\"Xunit\" />\n  </ItemGroup>\n</Project>", StringComparison.Ordinal));

            var invoice = Write(app, "Invoice.cs", Invoice);
            var test = Write(tests, "InvoiceTests.cs", "namespace Billing.Tests;\n\npublic class InvoiceTests\n{\n    public DateTime Checked { get; } = DateTime.Now;\n}\n");
            var whole = CodeAnalyzer.AnalyzeFolder(folder.Path, RulesFixture.Parse(ForbidsClock).ActiveRules);

            Assert.Equal(new string[] { test, invoice }, whole.FilesRead);
            Assert.Equal(2, whole.Findings.Count);
        }
    }

    private static string Write(string folder, string name, string text)
    {
        var path = Path.Combine(folder, name);

        Directory.CreateDirectory(folder);
        File.WriteAllText(path, text);

        return path;
    }
}