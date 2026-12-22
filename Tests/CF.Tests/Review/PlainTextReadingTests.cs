using System.IO;
using CF.Adapters.Machine;
using CF.Core.Ports;
using CF.Core.Setup;
using CF.Core.Updates;
using Xunit;

namespace CF.Tests.Review;

/// <summary>Checks the text presented by Doctor and by the update notice.</summary>
public sealed class PlainTextReadingTests
{
    /// <summary>Doctor counts general and diagnostic severity settings with either separator and inline comments.</summary>
    [Fact]
    public void DoctorCountsSeveritySettings()
    {
        var settings = """
            [*.cs]
              dotnet_analyzer_diagnostic.category-CodeStyle.SEVERITY : WARNING ; category default
            dotnet_diagnostic.IDE0005.severity=error# unused using
            code_quality.èquipe_rule.severity = Refactoring
            .severity = silent
            code quality.severity = none
            code_quality.other.severity = warning extra
            """;

        using(var folder = new TestFolder())
        {
            File.WriteAllText(Path.Combine(folder.Path, ".editorconfig"), settings);
            var context = new DoctorContext(new RepositoryLocation(folder.Path, null));

            var result = new EditorConfigDoctorCheck(new SystemFileSystem()).Run(context);

            Assert.Equal(DoctorOutcome.Passes, result.Outcome);
            Assert.Equal("At the root, with 3 lines that set a severity.", result.Found.ToString());
        }
    }

    /// <summary>The update notice keeps link labels and unlinked text in both of its forms.</summary>
    [Fact]
    public void ReleaseNotesKeepLinkLabelsAndUnlinkedText()
    {
        var markdown = "- See [**guide**](https://example.com/guide) and [the `[` operator](https://example.com/cli) for [details].";

        var summary = ReleaseNotes.Summarize(markdown, 200);
        var lines = ReleaseNotes.Lines(markdown, 200);

        Assert.Single(lines);
        Assert.Equal("• See guide and the [ operator for [details].", summary);
        Assert.Equal("See guide and the [ operator for [details].", lines[0].Text);
        Assert.Equal("See **guide** and the `[` operator for [details].", lines[0].Marked);
    }
}