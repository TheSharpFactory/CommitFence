using System;
using CF.Core.Review;
using CF.Tests.Rules.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// Checks that a rule on compiler warnings is not run without a build and asks for version 1.0.0.8.
/// </summary>
public sealed class CompilerWarningTests
{
    /// <summary>A compiler-warning rule with no conditions is not run without a build and needs 1.0.0.8.</summary>
    [Fact]
    public void UnconditionalCompilerWarningRuleIsNotRunWithoutBuildAndNeedsVersion1008()
    {
        using(var folder = new TestFolder())
        {
            TreeFiles.Write(folder.Path, "commitfence.json", /*lang=json,strict*/ """
                {
                    "rules": [
                        {
                            "id": "W1",
                            "language": "csharp",
                            "for": "compiler-warning",
                            "severity": "block",
                            "title": "No compiler warnings",
                            "forbid": true
                        }
                    ]
                }
                """);
            TreeFiles.Write(folder.Path, "src/Sample.cs", "namespace Sample;\n\npublic sealed class Sample\n{\n}\n");
            var commands = new CommandHarness(folder.Path);

            var result = commands.Run("review", "--files", "src/Sample.cs", "--settings", "commitfence.json");

            Assert.Equal(ExitCode.Incomplete, result.ExitCode);
            Assert.Contains("not run: W1", result.Output, StringComparison.Ordinal);
        }

        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {

            var added = fixture.Commands.Run("rules", "add", "W1", "--for", "compiler-warning", "--title", "No compiler warnings", "--forbid");

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("1.0.0.8", fixture.Settings().Requires);
        }
    }
}