using System.IO;
using CF.Adapters.Machine;
using CF.Core.Ports;
using CF.Core.Setup;
using CF.Languages.CSharp.EditorConfig;
using CF.Languages.CSharp.Toolchain;
using CF.Tests.Review.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>Reads the paths, versions and diagnostic titles supplied by the .NET SDK.</summary>
public sealed class SdkTextTests
{
    /// <summary>The selected SDK supplies its exact version and a directory with spaces.</summary>
    [Fact]
    public void FindsTheSelectedSdkInADirectoryWithSpaces()
    {
        var sdkRoot = Path.Combine("dotnet installations", "sdk");
        var version = "11.0.100-preview.2";
        var listing = $"11.0.100-preview.20 [other sdk]\r\n{version} [{sdkRoot}]  \r\n";
        var folder = new SdkFolder(new DotnetTool(Runner(version, listing)));

        var selected = folder.Find("repository");

        Assert.Equal(Path.Combine(sdkRoot, version), selected);
    }

    /// <summary>Doctor shows the full SDK version and the major and minor target framework.</summary>
    /// <param name="version">The version reported by dotnet.</param>
    [Theory]
    [InlineData("11.1.100-preview.2+build.5")]
    [InlineData("11.1.100+build.5")]
    public void ReportsTheFrameworkForAnSdkWithASuffix(string version)
    {
        using(var folder = new TestFolder())
        {
            var repository = new RepositoryLocation(folder.Path, null);
            var check = new SdkDoctorCheck("csharp", new DotnetTool(Runner(version, string.Empty)), new SystemFileSystem());

            var result = check.Run(DoctorFixtures.Context(repository));

            Assert.Equal(DoctorOutcome.Passes, result.Outcome);
            Assert.Equal(version, result.SdkVersion);
            Assert.Equal($"No global.json, so the newest: {version}, which provides the reference assemblies of net11.1.", result.Found.ToString());
        }
    }

    /// <summary>The newest analysis level supplies the full title, including interior punctuation.</summary>
    [Fact]
    public void LoadsTheHighestAnalysisLevelAndKeepsTitleColons()
    {
        using(var folder = new TestFolder())
        {
            var config = Path.Combine(folder.Path, "Sdks", "Microsoft.NET.Sdk", "analyzers", "build", "config");

            TreeFiles.Write(config, "analysislevel_9_all.globalconfig", "# CA1000: Older title\n");
            TreeFiles.Write(config, "AnalysisLevel_11_All.GlobalConfig", " #\tCa1000:  Use names: plain text.  \r\n");

            var titles = DiagnosticTitles.Load(new SystemFileSystem(), folder.Path);

            Assert.Equal("Use names: plain text", titles.Find("CA1000"));
            Assert.Equal("Use names: plain text", CommentTitle.From("  CA1000:\t Use names: plain text.  "));
        }
    }

    private static ScriptedProcessRunner Runner(string version, string listing)
    {
        var versionAnswer = new FixedProcessAnswer(ScriptedProcessRunner.Output(version + "\n"));
        var listAnswer = new FixedProcessAnswer(ScriptedProcessRunner.Output(listing));

        return new ScriptedProcessRunner()
            .Route(new RequestWithArgument("--version").Matches, versionAnswer.Answer)
            .Route(new RequestWithArgument("--list-sdks").Matches, listAnswer.Answer);
    }
}