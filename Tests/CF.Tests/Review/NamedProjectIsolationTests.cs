using System.Collections.Generic;
using CF.Core.Review;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// A review of named files by the real program reads each file on its own with the usings of its own project, whatever files
/// of that project and of others it read before.
/// </summary>
public sealed class NamedProjectIsolationTests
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

    private static string ForbidsStamp { get; } = /*lang=json,strict*/ """
        {
            "id": "STAMP",
            "language": "csharp",
            "for": "usage",
            "severity": "block",
            "title": "No stamp",
            "where": { "target": "Shop.Order.Stamp" },
            "forbid": true
        }
        """;

    // the global usings and the part of Order that would bind the names of Later, were the two files read together
    private static string Earlier { get; } = """
        global using System;
        global using Clock = System.DateTime;

        namespace Shop;

        public partial class Order
        {
            public object Stamp()
            {
                return DateTime.Now;
            }

            public object StampAgain()
            {
                return Stamp();
            }
        }
        """;

    private static string Later { get; } = """
        namespace Shop;

        public partial class Order
        {
            public object FromSystem()
            {
                return DateTime.Now;
            }

            public object FromAlias()
            {
                return Clock.Now;
            }

            public object FromOtherPart()
            {
                return Stamp();
            }
        }
        """;

    /// <summary>
    /// Two projects hold the same two files, and only one of them has ImplicitUsings. With their files named in turns, the
    /// second file of each binds DateTime only by the ImplicitUsings of its project, and never the global alias nor the other
    /// part of its class that the first file declares.
    /// </summary>
    [Fact]
    public void FilesNamedInTurnsAreEachReadAloneWithTheUsingsOfTheirProject()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("in-turns");

            repository.Write("commitfence.json", ReviewSources.Settings(ForbidsClock, ForbidsStamp));
            WriteProject(repository, "On", "enable");
            WriteProject(repository, "Off", "disable");

            var review = sandbox.RunProgram(repository.Folder, "review", "--files", "On/Earlier.cs", "Off/Earlier.cs", "On/Later.cs", "Off/Later.cs");

            // the whole report: On/Later.cs breaks one rule, Off/Later.cs none, and all four files were read
            var expected = new List<string>
            {
                "On/Earlier.cs(10,25): error CLOCK: Read the clock through a service",
                "On/Earlier.cs(15,16): error STAMP: No stamp",
                "Off/Earlier.cs(10,25): error CLOCK: Read the clock through a service",
                "Off/Earlier.cs(15,16): error STAMP: No stamp",
                "On/Later.cs(7,25): error CLOCK: Read the clock through a service",
                "4 of 4 files reviewed: 5 blocking, 0 warning."
            };

            Assert.Equal(expected, TextLines.NonEmpty(review.Output));
            Assert.Equal((int)ExitCode.Blocked, review.ExitCode);
        }
    }

    private static void WriteProject(SandboxRepository repository, string name, string implicitUsings)
    {
        repository.Write(name + "/" + name + ".csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <TargetFramework>net11.0</TargetFramework>\n    <ImplicitUsings>" + implicitUsings + "</ImplicitUsings>\n  </PropertyGroup>\n</Project>\n");
        repository.Write(name + "/Earlier.cs", Earlier);
        repository.Write(name + "/Later.cs", Later);
    }
}