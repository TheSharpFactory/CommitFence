using System;
using System.IO;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// The reviews of the real program on real git read the code of a project with the usings its build adds, as ImplicitUsings
/// and Using items give them, and with no using its project does not give.
/// </summary>
public sealed class ImplicitUsingsReviewTests
{
    private static string ForbidsClock { get; } = /*lang=json,strict*/ """
        {
            "id": "CLOCK",
            "language": "csharp",
            "for": "usage",
            "severity": "block",
            "title": "Read the clock through a service",
            "where": { "target": "System.DateTime.Now" },
            "forbid": true
        }
        """;

    private static string ForbidsLinqWhere { get; } = /*lang=json,strict*/ """
        {
            "id": "LINQ",
            "language": "csharp",
            "for": "usage",
            "severity": "block",
            "title": "No LINQ filter",
            "where": { "target": { "matches": "System.Linq.Enumerable.Where*" } },
            "forbid": true
        }
        """;

    private static string DotnetNewProject { get; } = "<Project Sdk=\"Microsoft.NET.Sdk\">\n\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <ImplicitUsings>enable</ImplicitUsings>\n    <Nullable>enable</Nullable>\n  </PropertyGroup>\n\n</Project>\n";

    private static string PlainProject { get; } = "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n";

    private static string Invoice { get; } = "namespace Billing;\n\npublic class Invoice\n{\n    public DateTime Issued { get; } = DateTime.Now;\n}\n";

    /// <summary>
    /// In a project as dotnet new writes it, DateTime.Now with no using of its own breaks the rule on the same file, line and
    /// rule in a review of named files, a whole review, a trial of the rule and a review of what is staged.
    /// </summary>
    [Fact]
    public void EveryReviewReadsTheUsingsOfADotnetNewProject()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("dotnet-new");

            repository.Write("commitfence.json", ReviewSources.Settings(ForbidsClock));
            repository.Write("Billing/Billing.csproj", DotnetNewProject);
            repository.Write("Billing/Invoice.cs", Invoice);
            repository.Commit("a project as dotnet new writes it");

            var files = sandbox.RunProgram(repository.Folder, "review", "--files", "Billing/Invoice.cs");
            var whole = sandbox.RunProgram(repository.Folder, "review", "--all");
            var trial = sandbox.RunProgram(repository.Folder, "rules", "try", "CLOCK", "Billing/Invoice.cs");

            repository.Write("Billing/Invoice.cs", Invoice.Replace("Issued", "IssuedAt", StringComparison.Ordinal));
            repository.Git("add", "Billing/Invoice.cs");

            var staged = sandbox.RunProgram(repository.Folder, "review", "--staged");

            Assert.Contains("Billing/Invoice.cs(5,48): error CLOCK:", files.Output, StringComparison.Ordinal);
            Assert.Contains("Billing/Invoice.cs(5,48): error CLOCK:", whole.Output, StringComparison.Ordinal);
            Assert.Contains("Billing/Invoice.cs(5,48): breaks it", trial.Output, StringComparison.Ordinal);
            Assert.Contains("Billing/Invoice.cs(5,50): error CLOCK:", staged.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A staged review reads the project as the index holds it: an ImplicitUsings disabled only in the working folder does
    /// not decide it, and a project file that is only in the index is found.
    /// </summary>
    [Fact]
    public void AStagedReviewReadsTheProjectAsTheIndexHoldsIt()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("staged-project");
            var projectFile = Path.Combine(repository.Folder, "Billing", "Billing.csproj");

            repository.Write("commitfence.json", ReviewSources.Settings(ForbidsClock));
            repository.Commit("settings");
            repository.Write("Billing/Billing.csproj", DotnetNewProject);
            repository.Write("Billing/Invoice.cs", Invoice);
            repository.Git("add", "Billing");
            repository.Write("Billing/Billing.csproj", DotnetNewProject.Replace(">enable<", ">disable<", StringComparison.Ordinal));

            var unstagedChange = sandbox.RunProgram(repository.Folder, "review", "--staged");

            File.Delete(projectFile);

            var onlyInTheIndex = sandbox.RunProgram(repository.Folder, "review", "--staged");

            Assert.Contains("Billing/Invoice.cs(5,48): error CLOCK:", unstagedChange.Output, StringComparison.Ordinal);
            Assert.Contains("Billing/Invoice.cs(5,48): error CLOCK:", onlyInTheIndex.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A whole review of a folder inside a project reads a project inside it with the Directory.Build.props nearest to it, as
    /// a review of the named file and a whole review of the repository do, also when that file lies between the folder
    /// reviewed and the outer project.
    /// </summary>
    [Fact]
    public void AReviewOfASubfolderReadsTheNearestBuildFiles()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("nested");

            repository.Write("commitfence.json", ReviewSources.Settings(ForbidsClock));
            repository.Write("Directory.Build.props", Props("enable"));
            repository.Write("P/P.csproj", PlainProject);
            repository.Write("P/sub/Directory.Build.props", Props("disable"));
            repository.Write("P/sub/inner/Q/Q.csproj", PlainProject);
            repository.Write("P/sub/inner/Q/X.cs", "namespace Q;\n\npublic class X\n{\n    public object Now()\n    {\n        return DateTime.Now;\n    }\n}\n");
            repository.Commit("a project below a folder with its own Directory.Build.props");

            var subfolder = sandbox.RunProgram(repository.Folder, "review", "--all", "P/sub/inner");
            var files = sandbox.RunProgram(repository.Folder, "review", "--files", "P/sub/inner/Q/X.cs");
            var whole = sandbox.RunProgram(repository.Folder, "review", "--all");

            foreach(var review in new string[] { subfolder.Output, files.Output, whole.Output })
            {
                Assert.DoesNotContain("error CLOCK", review, StringComparison.Ordinal);
                Assert.Contains("0 blocking", review, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// A trial of a rule on a file says what the reading of the file's project could not tell, in the words of a review; and
    /// with a settings file above the repository, it reads no Directory.Build.props above the repository.
    /// </summary>
    [Fact]
    public void ATrialOfARuleSaysWhatTheProjectCouldNotTellAndReadsNothingAboveTheRepository()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("trial");
            var above = Path.GetDirectoryName(repository.Folder);
            var outerSettings = Path.Combine(above, "commitfence.json");

            File.WriteAllText(outerSettings, ReviewSources.Settings(ForbidsClock));
            File.WriteAllText(Path.Combine(above, "Directory.Build.props"), Props("enable"));
            repository.Write("commitfence.json", ReviewSources.Settings(ForbidsClock));
            repository.Write("V06/V06.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <ImplicitUsings>enable</ImplicitUsings>\n    <ImplicitUsings Condition=\"'$(Configuration)' == 'Release'\">disable</ImplicitUsings>\n  </PropertyGroup>\n</Project>\n");
            repository.Write("V06/Invoice.cs", Invoice);
            repository.Write("Plain/Plain.csproj", PlainProject);
            repository.Write("Plain/Invoice.cs", Invoice);
            repository.Commit("a project whose ImplicitUsings cannot be told, and one with none");

            var trial = sandbox.RunProgram(repository.Folder, "rules", "try", "CLOCK", "V06/Invoice.cs");
            var outer = sandbox.RunProgram(repository.Folder, "rules", "try", "CLOCK", "Plain/Invoice.cs", "--settings", outerSettings);

            Assert.Contains("V06/V06.csproj: the condition of <ImplicitUsings> cannot be told without building, so the usings the .NET SDK adds with ImplicitUsings are not added.", trial.Output, StringComparison.Ordinal);
            Assert.Contains("0 breaks it", outer.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Projects whose builds add different usings are each read with their own, in a whole review as in a review of the named
    /// files: an alias of one project does not rebind the other project's own namespace of that name, and the LINQ that one
    /// project's ImplicitUsings brings does not take the place of another project's own extension method.
    /// </summary>
    [Fact]
    public void EachProjectIsReadWithItsOwnUsings()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("own-usings");

            repository.Write("commitfence.json", ReviewSources.Settings(ForbidsClock, ForbidsLinqWhere));
            repository.Write("A/A.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n    <Using Include=\"System\" Alias=\"Clock\" />\n  </ItemGroup>\n</Project>\n");
            repository.Write("A/Stamp.cs", "namespace A;\n\npublic class Stamp\n{\n    public object Now()\n    {\n        return Clock.DateTime.Now;\n    }\n}\n");
            repository.Write("B/B.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
            repository.Write("B/Clock.cs", "namespace Clock;\n\npublic static class DateTime\n{\n    public static int Now\n    {\n        get { return 0; }\n    }\n}\n");
            repository.Write("B/Reader.cs", "namespace B;\n\npublic class Reader\n{\n    public int Read()\n    {\n        return Clock.DateTime.Now;\n    }\n}\n");
            repository.Write("L/L.csproj", DotnetNewProject);
            repository.Write("L/Query.cs", "namespace L;\n\npublic class Query\n{\n    public object Pick()\n    {\n        var numbers = new List<int>();\n\n        return numbers.Where(IsBig);\n    }\n\n    private static bool IsBig(int value)\n    {\n        return value > 10;\n    }\n}\n");
            repository.Write("N/N.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
            repository.Write("N/Extensions/Filters.cs", "using System;\n\nnamespace N.Extensions;\n\npublic static class Filters\n{\n    public static object Where(this object items, Func<int, bool> keep)\n    {\n        return items;\n    }\n}\n");
            repository.Write("N/Use.cs", "using System.Collections.Generic;\nusing N.Extensions;\n\nnamespace N;\n\npublic class Use\n{\n    public object Pick()\n    {\n        var numbers = new List<int>();\n\n        return numbers.Where(IsBig);\n    }\n\n    private static bool IsBig(int value)\n    {\n        return value > 10;\n    }\n}\n");
            repository.Commit("four projects");

            var whole = sandbox.RunProgram(repository.Folder, "review", "--all");
            var files = sandbox.RunProgram(repository.Folder, "review", "--files", "A/Stamp.cs", "B/Reader.cs", "L/Query.cs", "N/Use.cs");

            foreach(var review in new string[] { whole.Output, files.Output })
            {
                Assert.Contains("A/Stamp.cs(7,", review, StringComparison.Ordinal);
                Assert.Contains("L/Query.cs(9,", review, StringComparison.Ordinal);
                Assert.DoesNotContain("B/Reader.cs(", review, StringComparison.Ordinal);
                Assert.DoesNotContain("N/Use.cs(", review, StringComparison.Ordinal);
                Assert.Contains("2 blocking", review, StringComparison.Ordinal);
            }
        }
    }

    private static string Props(string implicitUsings)
    {
        return "<Project>\n  <PropertyGroup>\n    <ImplicitUsings>" + implicitUsings + "</ImplicitUsings>\n  </PropertyGroup>\n</Project>\n";
    }
}