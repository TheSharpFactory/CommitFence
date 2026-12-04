using System.Collections.Generic;
using System.IO;
using System.Xml.Linq;
using CF.Analysis;
using CF.Analysis.Build;
using CF.Core.Rules;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks how the texts of a project's build files become the global usings the SDK would write, with a list of the SDK
/// written for the test as the SDK writes its own.
/// </summary>
public sealed class BuildUsingsTests
{
    private static string Folder { get; } = Path.Combine(TestPaths.Temp, "work", "App");

    private static string ProjectPath { get; } = Path.Combine(TestPaths.Temp, "work", "App", "App.csproj");

    private static string PropsPath { get; } = Path.Combine(TestPaths.Temp, "work", "Directory.Build.props");

    private static string TargetsPath { get; } = Path.Combine(TestPaths.Temp, "work", "Directory.Build.targets");

    private static string SdkPath { get; } = Path.Combine(TestPaths.Temp, "dotnet", "sdk", "11.0.100", "Microsoft.NET.Sdk.CSharp.props");

    private static string SdkGroup { get; } = """
        <ItemGroup Condition="'$(ImplicitUsings)' == 'true' Or '$(ImplicitUsings)' == 'enable'">
          <Using Include="System" />
          <Using Include="System.Linq" />
          <Using Include="System.Net.Http" Condition="'$(TargetFrameworkIdentifier)' != '.NETFramework'"/>
          <Using Include="System.Net.Http.Json" Condition="'$(TargetFrameworkIdentifier)' == '.NETCoreApp' And $([MSBuild]::VersionGreaterThanOrEquals('$(TargetFrameworkVersion)', '11.0'))" />
        </ItemGroup>
        """;

    /// <summary>
    /// The SDK's list is added when ImplicitUsings is enabled, and each of its items only for the target frameworks its own
    /// condition names; a project with several target frameworks gets the usings every one of them gets.
    /// </summary>
    [Fact]
    public void TheSdkListFollowsImplicitUsingsAndTheTargetFramework()
    {
        var modern = Read(Project("<TargetFramework>net11.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>"));
        var older = Read(Project("<TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>"));
        var framework = Read(Project("<TargetFramework>net48</TargetFramework><ImplicitUsings>true</ImplicitUsings>"));
        var several = Read(Project("<TargetFrameworks>net10.0;net11.0</TargetFrameworks><ImplicitUsings>enable</ImplicitUsings>"));
        var disabled = Read(Project("<TargetFramework>net11.0</TargetFramework><ImplicitUsings>disable</ImplicitUsings>"));

        Assert.Equal(Lines("System", "System.Linq", "System.Net.Http", "System.Net.Http.Json"), modern.Directives);
        Assert.Equal(Lines("System", "System.Linq", "System.Net.Http"), older.Directives);
        Assert.Equal(Lines("System", "System.Linq"), framework.Directives);
        Assert.Equal(Lines("System", "System.Linq", "System.Net.Http"), several.Directives);
        Assert.Empty(disabled.Directives);
        Assert.Empty(modern.Notes);
    }

    /// <summary>
    /// The files are read in the order MSBuild imports them: the last ImplicitUsings wins across Directory.Build.props, the
    /// project and Directory.Build.targets; a Using Remove removes what came before it; an alias and a static using are
    /// written as the SDK writes them, and two aliases of one namespace are two usings.
    /// </summary>
    [Fact]
    public void UsingItemsAreReadInImportOrder()
    {
        var props = new ProjectFileText(PropsPath, "<Project><PropertyGroup><ImplicitUsings>enable</ImplicitUsings></PropertyGroup></Project>");
        var project = Project("<TargetFramework>net11.0</TargetFramework><ImplicitUsings>disable</ImplicitUsings>", "<Using Remove=\"System.Linq\" /><Using Include=\"System\" Alias=\"Clock\" /><Using Include=\"System\" Alias=\"Time\" /><Using Include=\"System.Math\" Static=\"true\" />");
        var targets = new ProjectFileText(TargetsPath, "<Project><PropertyGroup><ImplicitUsings>enable</ImplicitUsings></PropertyGroup></Project>");
        var expected = new List<string>(Lines("System", "System.Net.Http", "System.Net.Http.Json"));

        expected.Add("global using Clock = global::System;");
        expected.Add("global using Time = global::System;");
        expected.Add("global using static global::System.Math;");

        var read = Read(props, project, targets);

        Assert.Equal(expected, read.Directives);
    }

    /// <summary>
    /// What cannot be told without building goes the way of fewer usings, and a note names the file and the element: an
    /// ImplicitUsings set under a condition on the configuration takes the SDK's list away, a Using to add under such a
    /// condition is not added, and a Using to remove under one is applied.
    /// </summary>
    [Fact]
    public void WhatCannotBeToldGoesTheWayOfFewerUsings()
    {
        var undecidedImplicit = Read(Project("<TargetFramework>net11.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><ImplicitUsings Condition=\"'$(Configuration)' == 'Release'\">disable</ImplicitUsings>"));
        var undecidedItems = Read(Project("<TargetFramework>net11.0</TargetFramework>", "<Using Include=\"Demo.Tools\" /><Using Include=\"Demo.Extra\" Condition=\"'$(Configuration)' == 'Debug'\" /><Using Remove=\"Demo.Tools\" Condition=\"'$(Configuration)' == 'Debug'\" />"));

        Assert.Empty(undecidedImplicit.Directives);
        Assert.Equal(ProjectPath, Assert.Single(undecidedImplicit.Notes).File);
        Assert.Equal("the condition of <ImplicitUsings> cannot be told without building, so the usings the .NET SDK adds with ImplicitUsings are not added.", undecidedImplicit.Notes[0].Sentence);

        Assert.Empty(undecidedItems.Directives);
        Assert.Equal(2, undecidedItems.Notes.Count);
        Assert.Equal("<Using Include=\"Demo.Extra\"> is not added: this depends on $(Configuration), which the files read do not set.", undecidedItems.Notes[0].Sentence);
        Assert.Equal("<Using Remove=\"Demo.Tools\"> is applied: this depends on $(Configuration), which the files read do not set.", undecidedItems.Notes[1].Sentence);
    }

    /// <summary>
    /// Two words that read true or false are compared as true or false, as MSBuild compares them: a Using under
    /// '$(UseSys)' != 'false' with UseSys set to no is not added, and ImplicitUsings set to on or Yes turns the SDK's list on
    /// through the SDK's own condition.
    /// </summary>
    [Fact]
    public void TrueAndFalseWordsAreComparedAsTrueAndFalse()
    {
        var no = Read(Project("<TargetFramework>net11.0</TargetFramework><UseSys>no</UseSys>", "<Using Include=\"System\" Condition=\"'$(UseSys)' != 'false'\" />"));
        var on = Read(Project("<TargetFramework>net11.0</TargetFramework><ImplicitUsings>on</ImplicitUsings>"));
        var yes = Read(Project("<TargetFramework>net11.0</TargetFramework><ImplicitUsings>Yes</ImplicitUsings>"));
        var all = Lines("System", "System.Linq", "System.Net.Http", "System.Net.Http.Json");

        Assert.Empty(no.Directives);
        Assert.Equal(all, on.Directives);
        Assert.Equal(all, yes.Directives);
    }

    /// <summary>
    /// A file the analysis does not follow may add or remove any using, so a project that imports one gets none, and a note
    /// says so; an Import inside an ImportGroup counts too. An Import of an SDK is the SDK, and an Import whose condition does
    /// not hold is not made.
    /// </summary>
    [Fact]
    public void AProjectThatImportsAFileGetsNoUsings()
    {
        var enabled = "<TargetFramework>net11.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings>";
        var imported = Read(Project(enabled, string.Empty, "<Import Project=\"off.props\" />"));
        var grouped = Read(Project(enabled, string.Empty, "<ImportGroup><Import Project=\"off.props\" /></ImportGroup>"));
        var sdk = Read(Project(enabled, string.Empty, "<Import Project=\"Sdk.targets\" Sdk=\"Microsoft.NET.Sdk\" />"));
        var notMade = Read(Project(enabled, string.Empty, "<Import Project=\"off.props\" Condition=\"'$(TargetFramework)' == 'net48'\" />"));

        Assert.Empty(imported.Directives);
        Assert.Equal(ProjectPath, Assert.Single(imported.Notes).File);
        Assert.Equal("<Import Project=\"off.props\"> is not followed, so the usings of the project are not read.", imported.Notes[0].Sentence);
        Assert.Empty(grouped.Directives);
        Assert.Single(grouped.Notes);
        Assert.Equal(4, sdk.Directives.Count);
        Assert.Equal(4, notMade.Directives.Count);
    }

    /// <summary>
    /// A note names the property of the condition that left its own element undecided: the second Using of a group under a
    /// condition on $(A) is named with $(A), not with the $(B) of the Using before it.
    /// </summary>
    [Fact]
    public void ANoteNamesThePropertyOfItsOwnCondition()
    {
        var read = Read(Project("<TargetFramework>net11.0</TargetFramework>", string.Empty, "<ItemGroup Condition=\"'$(A)' == 'x'\"><Using Include=\"Demo.One\" Condition=\"'$(B)' == 'y'\" /><Using Include=\"Demo.Two\" /></ItemGroup>"));

        Assert.Equal(2, read.Notes.Count);
        Assert.Equal("<Using Include=\"Demo.One\"> is not added: this depends on $(B), which the files read do not set.", read.Notes[0].Sentence);
        Assert.Equal("<Using Include=\"Demo.Two\"> is not added: this depends on $(A), which the files read do not set.", read.Notes[1].Sentence);
    }

    /// <summary>
    /// A project file that is not well-formed adds nothing and is named in a note; code with no project gets nothing, also
    /// when a Directory.Build.props sets usings.
    /// </summary>
    [Fact]
    public void ABrokenOrMissingProjectAddsNothing()
    {
        var broken = Read(new ProjectFileText(ProjectPath, "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup>"));
        var none = BuildUsings.Read(null, new ProjectFileText[] { new ProjectFileText(PropsPath, "<Project><ItemGroup><Using Include=\"System\" /></ItemGroup></Project>") }, MadeUpSdk);

        Assert.Empty(broken.Directives);
        Assert.Equal(ProjectPath, Assert.Single(broken.Notes).File);
        Assert.Empty(none.Directives);
        Assert.Null(none.Folder);
    }

    private static ProjectFileText Project(string properties, string items = "", string more = "")
    {
        return new ProjectFileText(ProjectPath, "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup>" + properties + "</PropertyGroup><ItemGroup>" + items + "</ItemGroup>" + more + "</Project>");
    }

    private static ProjectContext Read(params ProjectFileText[] files)
    {
        return BuildUsings.Read(Folder, files, MadeUpSdk);
    }

    private static SdkUsingList MadeUpSdk()
    {
        return new SdkUsingList(SdkPath, XElement.Parse(SdkGroup));
    }

    private static List<string> Lines(params string[] namespaces)
    {
        var lines = new List<string>();

        foreach(var name in namespaces)
        {
            lines.Add("global using global::" + name + ";");
        }

        return lines;
    }
}