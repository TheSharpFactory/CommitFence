using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Tests.Toolchain.Support;
using Xunit;
using RequestWithArgument = CF.Tests.Review.Support.RequestWithArgument;

namespace CF.Tests.Toolchain;

/// <summary>
/// The changed files and the project sketches go through a real review and the installed SDK.
/// </summary>
public sealed class ToolchainReachTests
{
    private static readonly string[] _appSources = new string[] { "App/Use.cs" };
    private static readonly string[] _coreSources = new string[] { "Core/Api.cs" };
    private static readonly RequestWithArgument _frameworksRequest = new RequestWithArgument("-getProperty:TargetFrameworks");

    private static string RedirectTargets { get; } = "<PropertyGroup><_DirectoryBuildTargetsFile>Repo.Build.targets</_DirectoryBuildTargetsFile></PropertyGroup>";

    /// <summary>The review skips an unrelated project only when its project file can be read.</summary>
    /// <param name="malformed">Whether the unrelated project file contains malformed XML.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnrelatedProjectIsSkippedOnlyIfItsXmlCanBeRead(bool malformed)
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            WriteProject(tree, "Good/Good.csproj");
            TreeFiles.Write(tree, "Good/Good.cs", TreeFiles.SourceText);
            if(malformed)
            {
                TreeFiles.Write(tree, "Broken/Broken.csproj", "<Project>");
            }
            else
            {
                WriteProject(tree, "Broken/Broken.csproj", """<Import Project="missing/does-not-exist.props" />""");
            }

            var review = Review(folder.Path, tree, ReviewHarness.Changed("Good/Good.cs"));

            AssertReviewed(review, "Good");
            if(malformed)
            {
                Assert.Equal(ExitCode.Incomplete, review.ExitCode);
                Assert.True(BuildCoverage.HasNamed(review.Coverage, "Broken", CoverageStatus.Failed));
                Assert.DoesNotContain("were not loaded", review.Summary, StringComparison.Ordinal);
            }
            else
            {
                Assert.Equal(ExitCode.Passed, review.ExitCode);
                Assert.False(BuildCoverage.HasNamed(review.Coverage, "Broken"));
                Assert.Contains("1 projects the change cannot reach were not loaded.", review.Summary, StringComparison.Ordinal);
            }
        }
    }

    /// <summary>A redirected build targets file keeps the owner of a linked source in the review.</summary>
    /// <param name="imported">Whether the redirection is declared in an imported project file.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RedirectedDirectoryBuildTargetsRetainTheOwner(bool imported)
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            if(imported)
                TreeFiles.Write(tree, "build/redirect.props", $"<Project>{RedirectTargets}</Project>");

            WriteProject(tree, "App/App.csproj", imported ? """<Import Project="../build/redirect.props" />""" : RedirectTargets);
            TreeFiles.Write(tree, "Repo.Build.targets", """<Project><ItemGroup><Compile Include="../Shared/Changed.cs" /></ItemGroup></Project>""");
            TreeFiles.Write(tree, "Shared/Changed.cs", TreeFiles.SourceText);

            var review = Review(folder.Path, tree, ReviewHarness.Changed("Shared/Changed.cs"));

            Assert.Equal(ExitCode.Passed, review.ExitCode);
            AssertReviewed(review, "App");
        }
    }

    /// <summary>Sibling references limit evaluation to the projects in the changed product.</summary>
    [Fact]
    public void SiblingProjectReferencesKeepEvaluationWithinTheChangedProduct()
    {
        var projects = new List<FakeProject>();
        var changedProduct = new List<string>();

        for(var i = 1; i <= 4; i++)
        {
            var product = $"Product{i}";
            var core = $"{product}/P{i}Core/P{i}Core";

            projects.Add(new FakeProject(core + ".csproj", new FakeUnit("net11.0", new List<string> { core + ".cs" }, new List<string>())));
            var libraries = new List<string>();

            for(var j = 1; j <= 8; j++)
            {
                var library = $"{product}/P{i}Lib{j}/P{i}Lib{j}";

                libraries.Add(library + ".csproj");
                projects.Add(new FakeProject(library + ".csproj", new FakeUnit("net11.0", new List<string> { library + ".cs" }, new List<string> { core + ".csproj" })));
            }

            var app = $"{product}/P{i}App/P{i}App";

            projects.Add(new FakeProject(app + ".csproj", new FakeUnit("net11.0", new List<string> { app + ".cs" }, libraries)));
            if(i != 1)
                continue;

            foreach(var project in projects)
            {
                changedProduct.Add(project.Name);
            }
        }

        using(var fixture = new FakeBuildFixture(TreeFiles.NoRules, projects.ToArray()))
        {
            var review = fixture.Review(ReviewHarness.Changed("Product1/P1Lib3/P1Lib3.cs"));

            var evaluated = new List<string>();

            foreach(var request in fixture.Dotnet.Requests)
            {
                if(_frameworksRequest.Matches(request))
                    evaluated.Add(Path.GetFileNameWithoutExtension(request.Arguments[1]));
            }

            StableSort.Sort(changedProduct, string.CompareOrdinal);
            StableSort.Sort(evaluated, string.CompareOrdinal);

            Assert.Equal(changedProduct, evaluated);
            Assert.Contains("30 projects the change cannot reach were not loaded.", review.Summary, StringComparison.Ordinal);
            Assert.Equal(ExitCode.Passed, review.ExitCode);
            AssertReviewed(review, "P1Lib3");
            AssertReviewed(review, "P1App");
        }
    }

    /// <summary>A reference through a non-C# project keeps its dependent in the review.</summary>
    /// <param name="extension">The extension of the non-C# project file.</param>
    [Theory]
    [InlineData("vbproj")]
    [InlineData("fsproj")]
    [InlineData("proj")]
    public void NonCSharpProjectReferenceKeepsItsDependentInTheReview(string extension)
    {
        var bridge = "Bridge/Bridge." + extension;
        var app = new FakeProject("App/App.csproj", new FakeUnit("net11.0", _appSources, new string[] { bridge }));
        var core = new FakeProject("Core/Core.csproj", new FakeUnit("net11.0", _coreSources, Array.Empty<string>()));

        using(var fixture = new FakeBuildFixture(TreeFiles.NoRules, app, core))
        {
            TreeFiles.Write(fixture.Tree, bridge, """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
              <ItemGroup><ProjectReference Include="../Core/Core.csproj" /></ItemGroup>
            </Project>
            """);

            fixture.Review(ReviewHarness.Changed("Core/Api.cs"));

            Assert.True(WasEvaluated(fixture.Dotnet.Requests, "App.csproj"));
        }
    }

    /// <summary>A wildcard in an imported file keeps both owners of the changed source in the review.</summary>
    [Fact]
    public void ImportWildcardRetainsBothOwnersOfTheChangedSource()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            WriteProject(tree, "First/First.csproj", """<Import Project="../build/common.props" />""");
            WriteProject(tree, "Second/Second.csproj", """<Import Project="../build/common.props" />""");
            TreeFiles.Write(tree, "build/common.props", """<Project><Import Project="items/shared.props" /></Project>""");
            TreeFiles.Write(tree, "build/items/shared.props", """<Project><ItemGroup><Compile Include="../shared/**/*.cs" /></ItemGroup></Project>""");
            TreeFiles.Write(tree, "shared/sub/Common.cs", TreeFiles.SourceText);

            var review = Review(folder.Path, tree, ReviewHarness.Changed("shared/sub/Common.cs"));

            AssertReviewed(review, "First");
            AssertReviewed(review, "Second");
        }
    }

    /// <summary>A project reference written with a property keeps its dependent in the review.</summary>
    [Fact]
    public void PropertyInReferenceRetainsTheDependent()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            WriteProject(tree, "Library/Library.csproj");
            TreeFiles.Write(tree, "Library/Source.cs", TreeFiles.SourceText);
            WriteProject(tree, "Consumer/Consumer.csproj", """
                <PropertyGroup><LibraryProject>../Library/Library.csproj</LibraryProject></PropertyGroup>
                <ItemGroup><ProjectReference Include="$(LibraryProject)" /></ItemGroup>
                """);
            TreeFiles.Write(tree, "Consumer/Use.cs", "namespace Consumer;\n\npublic class Use : N.C\n{\n}\n");

            var review = Review(folder.Path, tree, ReviewHarness.Changed("Library/Source.cs"));

            AssertReviewed(review, "Library");
            AssertReviewed(review, "Consumer");
        }
    }

    /// <summary>A change to Directory.Build.props keeps the projects beneath it in the review.</summary>
    [Fact]
    public void DirectoryBuildPropsChangeRetainsTheProjectsUnderIt()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            WriteProject(tree, "Product/First/First.csproj");
            WriteProject(tree, "Product/Second/Second.csproj");
            TreeFiles.Write(tree, "Product/First/Source.cs", TreeFiles.SourceText);
            TreeFiles.Write(tree, "Product/Second/Source.cs", TreeFiles.SourceText);
            TreeFiles.Write(tree, "Product/Directory.Build.props", """
                <Project><PropertyGroup><DefineConstants>IN_PRODUCT</DefineConstants></PropertyGroup></Project>
                """);

            var review = Review(folder.Path, tree, ReviewHarness.Changed("Product/Directory.Build.props"));

            AssertReviewed(review, "First");
            AssertReviewed(review, "Second");
        }
    }

    /// <summary>A changed source linked from outside a project keeps its owner in the review.</summary>
    [Fact]
    public void LinkOutsideTheProjectRetainsItsOwner()
    {
        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            WriteProject(tree, "Library/Library.csproj", """
                <ItemGroup><Compile Include="Local.cs;../Shared/Linked.cs" Link="Linked.cs" /></ItemGroup>
                <PropertyGroup><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup>
                """);
            TreeFiles.Write(tree, "Library/Local.cs", "namespace N;\n\npublic class Local\n{\n}\n");
            TreeFiles.Write(tree, "Shared/Linked.cs", TreeFiles.SourceText);

            var review = Review(folder.Path, tree, ReviewHarness.Changed("Shared/Linked.cs"));

            AssertReviewed(review, "Library");
        }
    }

    private static void WriteProject(string tree, string path, string contents = "")
    {
        TreeFiles.Write(tree, path, $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
              {contents}
            </Project>
            """);
    }

    private static ReviewResult Review(string root, string tree, ChangedFile change)
    {
        TreeFiles.Write(tree, "commitfence.json", TreeFiles.NoRules);
        var runner = new IsolatedProcessRunner(Path.Combine(root, "home"), Path.Combine(root, "packages"));
        var harness = ReviewHarness.ForCSharp(runner, Path.Combine(root, "data"), new FolderSnapshots(tree), new EmptyTreeGit());

        return harness.Review(ChangeSet.ForChanges(new ChangeSetRequest
        {
            Label = "the change",
            BeforeTree = "tree-before",
            Tree = "tree-after",
            Files = new List<ChangedFile> { change },
            Note = string.Empty
        }, new List<string>()));
    }

    private static void AssertReviewed(ReviewResult review, string project)
    {
        var label = project + " (net11.0)";
        var reviewed = BuildCoverage.SingleNamed(review.Coverage, label);

        Assert.Equal(CoverageStatus.Reviewed, reviewed.Status);
    }

    private static bool WasEvaluated(IReadOnlyList<ProcessRequest> requests, string projectFile)
    {
        foreach(var request in requests)
        {
            if(_frameworksRequest.Matches(request) && string.CompareOrdinal(Path.GetFileName(request.Arguments[1]), projectFile) == 0)
                return true;
        }

        return false;
    }
}