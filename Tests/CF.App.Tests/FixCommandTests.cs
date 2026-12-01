using System;
using System.Globalization;
using System.IO;
using System.Text;
using CF.App.Tests.Support;
using CF.Cli.Commands;
using CF.Composition;
using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Services;
using Xunit;

namespace CF.Integration.Tests;

/// <summary>
/// The fix command: it prepares the fix of one rule in one file from the working file, with no review, and writes it in place
/// only with --apply.
/// </summary>
public sealed class FixCommandTests
{
    private static string BracesRule { get; } = /*lang=json,strict*/ """{"id":"T-BRACES","language":"csharp","for":"if-statement","severity":"block","title":"An if has braces","require":{"braces":true}}""";

    private static string NoBlankRule { get; } = /*lang=json,strict*/ """{"id":"T-NOBLANK","language":"csharp","for":"statement","severity":"block","title":"No blank line before a statement","require":{"blankLineBefore":false}}""";

    private static string NoWriterRule { get; } = /*lang=json,strict*/ """{"id":"T-NOWRITER","language":"csharp","for":"class","severity":"block","title":"A class is named like its file","require":{"isNamedLikeFile":true}}""";

    private static string Source { get; } = "class A\r\n{\r\n    void M(int x)\r\n    {\r\n        if(x > 0) return;\r\n    }\r\n}\r\n";

    /// <summary>
    /// Without --apply the command prints the patch and the file is the one it was; with --apply the file is fixed.
    /// </summary>
    [Fact]
    public void WithoutApplyItPrintsThePatchAndWithApplyItFixesTheFile()
    {
        using(var scratch = new TestFolder())
        {
            var run = new FixRun(scratch.Path);
            var before = run.Write("Sample.cs", Source);

            Assert.Equal(ExitCode.Passed, run.Command("fix", "T-BRACES", "Sample.cs"));
            Assert.Contains("-        if(x > 0) return;", run.Output, StringComparison.Ordinal);
            Assert.Contains("+            return;", run.Output, StringComparison.Ordinal);
            Assert.Equal(before, File.ReadAllBytes(run.PathOf("Sample.cs")));

            Assert.Equal(ExitCode.Passed, run.Command("fix", "T-BRACES", "Sample.cs", "--apply"));
            Assert.Contains("Applied the fix to Sample.cs.", run.Output, StringComparison.Ordinal);
            Assert.NotEqual(before, File.ReadAllBytes(run.PathOf("Sample.cs")));
            Assert.Contains("return;\r\n        }\r\n", File.ReadAllText(run.PathOf("Sample.cs")), StringComparison.Ordinal);
            Assert.Equal(ExitCode.Blocked, run.Command("fix", "T-BRACES", "Sample.cs"));
            Assert.Equal("Nothing to fix: this file does not break the rule." + Environment.NewLine, run.Error);
        }
    }

    /// <summary>
    /// The options of a review are refused as any unknown option is, and no file is touched.
    /// </summary>
    [Fact]
    public void TheOptionsOfAReviewAreRefused()
    {
        using(var scratch = new TestFolder())
        {
            var run = new FixRun(scratch.Path);
            var before = run.Write("Sample.cs", Source);

            foreach(var option in new string[] { "--push", "--head", "--staged", "--base", "--all" })
            {
                Assert.Equal(ExitCode.BadSettingsOrUsage, run.Command("fix", "T-BRACES", "Sample.cs", option));
                Assert.Contains($"'{option}' is not understood here.", run.Error, StringComparison.Ordinal);
            }

            Assert.Equal(before, File.ReadAllBytes(run.PathOf("Sample.cs")));
        }
    }

    /// <summary>
    /// A rule with no writer answers its sentence and the file is not touched.
    /// </summary>
    [Fact]
    public void ARuleWithNoWriterAnswersItsSentence()
    {
        using(var scratch = new TestFolder())
        {
            var run = new FixRun(scratch.Path);

            run.Write("Sample.cs", Source);

            Assert.Equal(ExitCode.Blocked, run.Command("fix", "T-NOWRITER", "Sample.cs", "--apply"));
            Assert.Equal("No automatic fix for this rule." + Environment.NewLine, run.Error);
            Assert.Equal(string.Empty, run.Output);
        }
    }

    /// <summary>
    /// A fix that removes a blank line prints a patch with no ending of lines, and the rule in the settings of the folder is the one used.
    /// </summary>
    [Fact]
    public void AFixOfTheOtherRuleRemovesTheBlankLine()
    {
        using(var scratch = new TestFolder())
        {
            var run = new FixRun(scratch.Path);

            run.Write("Sample.cs", "class A\r\n{\r\n    void M()\r\n    {\r\n        Do();\r\n\r\n        Do();\r\n    }\r\n}\r\n");

            Assert.Equal(ExitCode.Passed, run.Command("fix", "T-NOBLANK", "Sample.cs"));
            Assert.Contains("         Do();\n-\n         Do();\n", run.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("\r", run.Output, StringComparison.Ordinal);

            Assert.Equal(ExitCode.Passed, run.Command("fix", "T-NOBLANK", "Sample.cs", "--apply"));
            Assert.Equal(Encoding.UTF8.GetBytes("class A\r\n{\r\n    void M()\r\n    {\r\n        Do();\r\n        Do();\r\n    }\r\n}\r\n"),
                File.ReadAllBytes(run.PathOf("Sample.cs")));
        }
    }

    /// <summary>Invalid default settings and an absent explicit settings file both return the settings exit code.</summary>
    /// <param name="useMissingPath">Whether to pass the path of a settings file that does not exist.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrongSettingsAreReportedOnTheErrorStream(bool useMissingPath)
    {
        using(var scratch = new TestFolder())
        {
            var run = new FixRun(scratch.Path);
            var before = run.Write("Sample.cs", Source);

            run.Write("commitfence.json", "{");

            var code = useMissingPath
                ? run.Command("fix", "T-BRACES", "Sample.cs", "--settings", "missing.json")
                : run.Command("fix", "T-BRACES", "Sample.cs");

            Assert.Equal(ExitCode.BadSettingsOrUsage, code);
            Assert.Equal(string.Empty, run.Output);
            Assert.Equal(before, File.ReadAllBytes(run.PathOf("Sample.cs")));
            if(useMissingPath)
            {
                Assert.Equal($"No automatic fix: {run.PathOf("missing.json")}: The settings file does not exist.{Environment.NewLine}", run.Error);
            }
            else
            {
                var message = "The file is not valid JSON: Expected depth to be zero at the end of the JSON payload.";

                Assert.Equal($"No automatic fix: {run.PathOf("commitfence.json")}(1,2): {message}{Environment.NewLine}", run.Error);
            }
        }
    }

    /// <summary>The command prints the exact location and reason for a place left by a partial fix.</summary>
    [Fact]
    public void APlaceLeftAloneHasItsLocationAndReasonOnOneLine()
    {
        using(var scratch = new TestFolder())
        {
            var run = new FixRun(scratch.Path);
            var rule = /*lang=json,strict*/ """{"id":"T-NOTHIS","language":"csharp","for":"construct","severity":"block","title":"No this qualification","where":{"kind":"this-access"},"forbid":true}""";
            var before = run.Write("Sample.cs", "class C\n{\n    int x;\n    int y;\n\n    void M(int x)\n    {\n    this.x = x; this.y = 1;\n    }\n}\n");
            var previousCulture = CultureInfo.CurrentCulture;

            run.Write("commitfence.json", "{\"rules\":[" + rule + "]}");

            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");

                Assert.Equal(ExitCode.Passed, run.Command("fix", "T-NOTHIS", "Sample.cs"));
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }

            Assert.EndsWith("Sample.cs(8,5): not fixed: `x` alone would mean the parameter, not the member" + Environment.NewLine, run.Output, StringComparison.Ordinal);
            Assert.Equal(before, File.ReadAllBytes(run.PathOf("Sample.cs")));
        }
    }

    private sealed class FixRun
    {
        private readonly string _folder;
        private readonly StringWriter _output = new StringWriter();
        private readonly StringWriter _error = new StringWriter();

        public FixRun(string folder)
        {
            _folder = folder;
            File.WriteAllText(Path.Combine(folder, "commitfence.json"), "{\"rules\":[" + BracesRule + "," + NoBlankRule + "," + NoWriterRule + "]}");
        }

        public string Output
        {
            get { return _output.ToString(); }
        }

        public string Error
        {
            get { return _error.ToString(); }
        }

        public string PathOf(string file)
        {
            return Path.Combine(_folder, file);
        }

        public byte[] Write(string file, string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);

            File.WriteAllBytes(PathOf(file), bytes);

            return bytes;
        }

        public ExitCode Command(params string[] args)
        {
            _output.GetStringBuilder().Clear();
            _error.GetStringBuilder().Clear();

            var opened = new OpenedFolder
            {
                FolderPath = _folder,
                SettingsPath = Path.Combine(_folder, "commitfence.json"),
                SettingsExist = true,
                Name = "try",
                InsideRepository = true,
                Repository = new RepositoryLocation(_folder, Path.Combine(_folder, ".git"))
            };
            var environment = new CommandEnvironment
            {
                CurrentFolder = _folder,
                ProgramFolder = _folder,
                ProgramPath = Path.Combine(_folder, "commitfence"),
                Input = TextReader.Null,
                Output = _output,
                Error = _error,
                ShowTrace = false
            };
            var services = new CommitFenceServices
            {
                Folders = new FixedFolderService(opened),
                Fixes = CompositionRoot.Create().Fixes
            };

            return new CommandRunner(services, environment).Run(args);
        }
    }
}