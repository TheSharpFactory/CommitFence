using System;
using System.IO;
using System.Text;
using CF.Core.Fixes;
using CF.Core.Services;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// How <see cref="FixService" /> prepares the fix of one rule in one file from the working file, and applies
/// it in place.
/// </summary>
public sealed class FixServiceTests
{
    private static string Source { get; } = "class A\n{\n    void M(int x)\n    {\n        if(x > 0) return;\n    }\n}\n";

    private static string Fixed { get; } = "class A\n{\n    void M(int x)\n    {\n        if(x > 0)\n        {\n            return;\n        }\n    }\n}\n";

    private static string TwoPlaces { get; } = "class A\n{\n    void M(int x)\n    {\n        // commitfence:allow T-BRACES: this one stays\n        if(x > 0) return;\n\n        if(x < 0) return;\n    }\n}\n";

    /// <summary>
    /// A file with a UTF-8 byte order mark and CRLF line endings comes back with both, and its bytes outside the fixed place
    /// are the ones it had.
    /// </summary>
    [Fact]
    public void AFixKeepsTheUtf8MarkAndTheCrlfEndings()
    {
        var utf8 = new UTF8Encoding(true);

        AssertFixKeeps(BytesOf(utf8, Source), BytesOf(utf8, Fixed));
    }

    /// <summary>
    /// A file without a byte order mark stays without one.
    /// </summary>
    [Fact]
    public void AFileWithoutAMarkStaysWithoutOne()
    {
        var utf8 = new UTF8Encoding(false);

        AssertFixKeeps(BytesOf(utf8, Source), BytesOf(utf8, Fixed));
    }

    /// <summary>
    /// A UTF-16 file comes back as UTF-16 with its mark.
    /// </summary>
    [Fact]
    public void AUtf16FileComesBackUtf16WithItsMark()
    {
        var utf16 = new UnicodeEncoding(false, true);

        AssertFixKeeps(BytesOf(utf16, Source), BytesOf(utf16, Fixed));
    }

    /// <summary>
    /// A file with a byte that is not valid UTF-8 is refused, and the file is not changed.
    /// </summary>
    [Fact]
    public void AFileWithAnInvalidByteIsRefusedAndNotChanged()
    {
        var bytes = Encoding.UTF8.GetBytes(Source);

        bytes[0] = 0xFF;

        using(var folder = new TestFolder())
        {
            var place = new FixPlace(folder, new CountingFileSystem(), FixPlace.SettingsWith(FixPlace.BracesRule));

            place.Write("Sample.cs", bytes);

            var answer = place.Service.SuggestFix(new FixRequest(place.Repository, "T-BRACES", "Sample.cs"));

            Assert.Null(answer.Fix);
            Assert.Equal("No automatic fix: the file is not UTF-8 or UTF-16.", answer.NoFixText);
            Assert.Equal(bytes, File.ReadAllBytes(place.PathOf("Sample.cs")));
        }
    }

    /// <summary>
    /// A UTF-32 mark is refused, though a UTF-32 little-endian mark starts like a UTF-16 one.
    /// </summary>
    [Fact]
    public void AUtf32MarkIsRefused()
    {
        var utf32 = new UTF32Encoding(false, true);

        using(var folder = new TestFolder())
        {
            var place = new FixPlace(folder, new CountingFileSystem(), FixPlace.SettingsWith(FixPlace.BracesRule));

            place.Write("Sample.cs", BytesOf(utf32, Source));

            var answer = place.Service.SuggestFix(new FixRequest(place.Repository, "T-BRACES", "Sample.cs"));

            Assert.Equal("No automatic fix: the file is not UTF-8 or UTF-16.", answer.NoFixText);
        }
    }

    /// <summary>
    /// A place under an allow comment for the rule is not touched; the same place is fixed when the comment names another rule.
    /// </summary>
    [Fact]
    public void APlaceUnderAnAllowCommentForTheRuleIsLeftAloneButNotOneForAnotherRule()
    {
        using(var folder = new TestFolder())
        {
            var place = new FixPlace(folder, new CountingFileSystem(), FixPlace.SettingsWith(FixPlace.BracesRule));

            place.Write("Sample.cs", Encoding.UTF8.GetBytes(TwoPlaces));

            var request = new FixRequest(place.Repository, "T-BRACES", "Sample.cs");
            var fix = place.Service.SuggestFix(request).Fix;

            Assert.Equal(1, fix.PlacesFixed);
            Assert.DoesNotContain("-        if(x > 0) return;", fix.Patch, StringComparison.Ordinal);
            Assert.Contains("-        if(x < 0) return;", fix.Patch, StringComparison.Ordinal);

            place.Write("Sample.cs", Encoding.UTF8.GetBytes(TwoPlaces.Replace("allow T-BRACES", "allow T-OTHER", StringComparison.Ordinal)));

            fix = place.Service.SuggestFix(request).Fix;

            Assert.Equal(2, fix.PlacesFixed);
            Assert.Contains("-        if(x > 0) return;", fix.Patch, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A file outside the paths of the rule is refused with its sentence, and a rule that is disabled is not found.
    /// </summary>
    [Fact]
    public void AFileOutsideThePathsIsRefusedAndADisabledRuleIsNotFound()
    {
        using(var folder = new TestFolder())
        {
            var place = new FixPlace(folder, new CountingFileSystem(), FixPlace.SettingsWith(FixPlace.OnlyUnderSrc, FixPlace.DisabledRule));

            place.Write("Sample.cs", Encoding.UTF8.GetBytes(Source));

            var outside = place.Service.SuggestFix(new FixRequest(place.Repository, "T-SRC", "Sample.cs"));
            var disabled = place.Service.SuggestFix(new FixRequest(place.Repository, "T-OFF", "Sample.cs"));

            Assert.Equal("This rule does not cover this file.", outside.NoFixText);
            Assert.Equal("No automatic fix: no active rule has the id \"T-OFF\".", disabled.NoFixText);
        }
    }

    /// <summary>
    /// A rule that cannot be fixed says so for a file it does not cover and for a file that is not code; a rule that can be fixed
    /// keeps the sentence that says it does not cover a file outside its paths.
    /// </summary>
    [Fact]
    public void ARuleWithNoWriterSaysSoWhateverTheFile()
    {
        using(var folder = new TestFolder())
        {
            var rules = FixPlace.SettingsWith(FixPlace.NoWriterOnlyUnderSrc, FixPlace.NoWriterRule, FixPlace.OnlyUnderSrc);
            var place = new FixPlace(folder, new CountingFileSystem(), rules);

            place.Write("Sample.cs", Encoding.UTF8.GetBytes(Source));
            place.Write("App.sln", Encoding.UTF8.GetBytes("Microsoft Visual Studio Solution File, Format Version 12.00"));
            place.Write("App.csproj", Encoding.UTF8.GetBytes("<Project />"));

            var outsidePaths = place.Service.SuggestFix(new FixRequest(place.Repository, "T-NOWRITER-SRC", "Sample.cs"));
            var solution = place.Service.SuggestFix(new FixRequest(place.Repository, "T-NOWRITER", "App.sln"));
            var project = place.Service.SuggestFix(new FixRequest(place.Repository, "T-NOWRITER", "App.csproj"));
            var fixable = place.Service.SuggestFix(new FixRequest(place.Repository, "T-SRC", "Sample.cs"));

            Assert.Equal("No automatic fix for this rule.", outsidePaths.NoFixText);
            Assert.Equal("No automatic fix for this rule.", solution.NoFixText);
            Assert.Equal("No automatic fix for this rule.", project.NoFixText);
            Assert.Equal("This rule does not cover this file.", fixable.NoFixText);
        }
    }

    /// <summary>
    /// A rule with no writer answers its own sentence, with nothing after it; a file that breaks nothing says so.
    /// </summary>
    [Fact]
    public void ARuleWithNoWriterAndAFileThatBreaksNothingAnswerTheirSentences()
    {
        using(var folder = new TestFolder())
        {
            var place = new FixPlace(folder, new CountingFileSystem(), FixPlace.SettingsWith(FixPlace.NoWriterRule, FixPlace.BracesRule));

            place.Write("Sample.cs", Encoding.UTF8.GetBytes(Fixed));

            var noWriter = place.Service.SuggestFix(new FixRequest(place.Repository, "T-NOWRITER", "Sample.cs"));
            var nothing = place.Service.SuggestFix(new FixRequest(place.Repository, "T-BRACES", "Sample.cs"));

            Assert.Equal("No automatic fix for this rule.", noWriter.NoFixText);
            Assert.Equal("Nothing to fix: this file does not break the rule.", nothing.NoFixText);
        }
    }

    /// <summary>
    /// The file is opened once for a fix; the settings are read by their own path.
    /// </summary>
    [Fact]
    public void TheFileIsReadOnce()
    {
        using(var folder = new TestFolder())
        {
            var files = new CountingFileSystem();
            var place = new FixPlace(folder, files, FixPlace.SettingsWith(FixPlace.BracesRule));

            place.Write("Sample.cs", Encoding.UTF8.GetBytes(Source));

            var answer = place.Service.SuggestFix(new FixRequest(place.Repository, "T-BRACES", "Sample.cs"));

            Assert.NotNull(answer.Fix);
            Assert.Equal(1, files.OpensOf("Sample.cs"));
        }
    }

    /// <summary>
    /// When the replace fails and the deletion of the temporary file fails too, one answer carries the reason of the replace and
    /// the name of the file left behind, and nothing is thrown.
    /// </summary>
    [Fact]
    public void AFailedReplaceAndAFailedDeletionAreOneAnswerWithBothFacts()
    {
        using(var folder = new TestFolder())
        {
            var files = new CountingFileSystem();
            var place = new FixPlace(folder, files, FixPlace.SettingsWith(FixPlace.BracesRule));

            place.Write("Sample.cs", Encoding.UTF8.GetBytes(Source));

            var fix = place.Service.SuggestFix(new FixRequest(place.Repository, "T-BRACES", "Sample.cs")).Fix;

            files.FailsReplace = true;
            files.FailsDelete = true;

            var applied = place.Service.ApplyFix(fix);
            var leftover = Directory.GetFiles(folder.Path, "Sample.cs.*.new");

            Assert.False(applied.Succeeded);
            Assert.StartsWith("the file is in use. The temporary file Sample.cs.", applied.Reason, StringComparison.Ordinal);
            Assert.EndsWith(".new was left behind.", applied.Reason, StringComparison.Ordinal);
            Assert.Contains(Path.GetFileName(Assert.Single(leftover)), applied.Reason, StringComparison.Ordinal);
            Assert.Equal(Encoding.UTF8.GetBytes(Source), File.ReadAllBytes(place.PathOf("Sample.cs")));
        }
    }

    /// <summary>
    /// A file that changed after the fix was prepared is not written, and the answer says that the fix is to be prepared again,
    /// as the command line and the app both give it.
    /// </summary>
    [Fact]
    public void AFileChangedAfterTheFixWasPreparedIsNotWrittenAndTheAnswerSaysSo()
    {
        using(var folder = new TestFolder())
        {
            var place = new FixPlace(folder, new CountingFileSystem(), FixPlace.SettingsWith(FixPlace.BracesRule));

            place.Write("Sample.cs", Encoding.UTF8.GetBytes(Source));

            var fix = place.Service.SuggestFix(new FixRequest(place.Repository, "T-BRACES", "Sample.cs")).Fix;
            var changed = Encoding.UTF8.GetBytes(Source + "// changed\n");

            place.Write("Sample.cs", changed);

            var applied = place.Service.ApplyFix(fix);

            Assert.False(applied.Succeeded);
            Assert.True(applied.FileChanged);
            Assert.Equal("The file changed after the fix was prepared. Prepare the fix again.", applied.Reason);
            Assert.Equal(changed, File.ReadAllBytes(place.PathOf("Sample.cs")));
        }
    }

    private static byte[] BytesOf(Encoding encoding, string text)
    {
        var mark = encoding.GetPreamble();
        var content = encoding.GetBytes(text.ReplaceLineEndings("\r\n"));
        var bytes = new byte[mark.Length + content.Length];

        mark.CopyTo(bytes, 0);
        content.CopyTo(bytes, mark.Length);

        return bytes;
    }

    private static void AssertFixKeeps(byte[] before, byte[] expected)
    {
        using(var folder = new TestFolder())
        {
            var place = new FixPlace(folder, new CountingFileSystem(), FixPlace.SettingsWith(FixPlace.BracesRule));

            place.Write("Sample.cs", before);

            var answer = place.Service.SuggestFix(new FixRequest(place.Repository, "T-BRACES", "Sample.cs"));

            Assert.Equal(before, File.ReadAllBytes(place.PathOf("Sample.cs")));
            Assert.Equal(expected, answer.Fix.After.ToArray());
            Assert.True(place.Service.ApplyFix(answer.Fix).Succeeded);
            Assert.Equal(expected, File.ReadAllBytes(place.PathOf("Sample.cs")));
            Assert.Single(Directory.GetFiles(folder.Path, "Sample*"));
        }
    }
}