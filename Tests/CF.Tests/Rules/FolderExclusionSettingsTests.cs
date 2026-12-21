using System;
using System.Collections.Generic;
using CF.Adapters.Machine;
using CF.Core.Code;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CF.Core.Setup;
using CF.Core.Structure;
using CF.Languages.CSharp;
using CF.Tests.Rules.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// The excludeFolders key of commitfence.json: how it is read, checked, kept by every change and save, and refused in a
/// shared rule file.
/// </summary>
public sealed class FolderExclusionSettingsTests
{
    private static string Shared { get; } = "shared.json";
    private static string Structure { get; } = "\"structure\": {\"modules\":{\"core\":[]},\"directions\":{}}";
    private static string FirstRelease { get; } = "1.0.0.22";

    /// <summary>
    /// What a save of excluded folders requires from this build: 1.0.0.22, the first release that reads the key, or the
    /// build's own version while the source is still numbered as the release before it.
    /// </summary>
    internal static string FoldersRequire { get; } = RequiredFromThisBuild();

    private static readonly string[] _normalized = new string[] { "generated/code", "**/bin", "src/Old" };
    private static readonly string[] _saved = new string[] { "generated/code", "**/bin" };
    private static readonly string[] _other = new string[] { "**/obj" };
    private static readonly string[] _asWritten = new string[] { "generated\\code\\", "**/bin" };
    private static readonly string[] _twice = new string[] { "bin/", "bin" };

    /// <summary>
    /// Each folder is kept with forward slashes and no trailing slash, in the order of the file; no key means none.
    /// </summary>
    [Fact]
    public void TheFoldersAreReadNormalizedInTheirOrder()
    {
        var settings = RulesFixture.Parse(/*lang=json,strict*/ """{ "excludeFolders": ["generated\\code/", "**/bin", "src\\Old"], "rules": [] }""");
        var none = RulesFixture.Parse(/*lang=json,strict*/ """{ "rules": [] }""");

        Assert.Equal(_normalized, settings.ExcludeFolders);
        Assert.Empty(none.ExcludeFolders);
        Assert.Empty(new RuleSettings(new List<RuleDefinition>()).ExcludeFolders);
    }

    /// <summary>
    /// A file without the key is written back exactly as the product wrote it: no empty key is added.
    /// </summary>
    [Fact]
    public void AFileWithoutTheKeyIsWrittenBackByteForByte()
    {
        using(var fixture = RulesFixture.Canonical(RulesFixture.BracedIfRule))
        {
            var text = fixture.SettingsText();
            var settings = RulesFixture.Parse(text);
            var cleared = settings.WithExcludeFolders(Array.Empty<string>());

            Assert.Equal(text, new SettingsWriter("\n").Write(settings));
            Assert.Equal(text, new SettingsWriter("\n").Write(cleared));
            Assert.DoesNotContain("excludeFolders", text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A wrong folder, a null or a value of the wrong type is refused at its own line and column.
    /// </summary>
    /// <param name="value">The JSON of the second folder.</param>
    /// <param name="expected">A part of the message.</param>
    [Theory]
    [InlineData("\"\"", "is empty")]
    [InlineData("\"  \"", "is empty")]
    [InlineData("\"/src\"", "is rooted")]
    [InlineData("\"\\\\\\\\server\\\\share\"", "is rooted")]
    [InlineData("\"C:/src\"", "names a drive")]
    [InlineData("\"a//b\"", "empty segment")]
    [InlineData("\"./a\"", "'.' or '..' segment")]
    [InlineData("\"a/../b\"", "'.' or '..' segment")]
    [InlineData("\"**/\"", "no folder after '**/'")]
    [InlineData("\"src/*\"", "holds a wildcard")]
    [InlineData("\"**/b?n\"", "holds a wildcard")]
    [InlineData("\"a/**/b\"", "holds a wildcard")]
    [InlineData("null", "is null")]
    [InlineData("1", "wrong type")]
    public void AWrongFolderIsRefusedAtItsPlace(string value, string expected)
    {
        var beforeValue = "  \"excludeFolders\": [\"ok\", ";
        var thrown = ReadRefused("{\n  \"rules\": [],\n" + beforeValue + value + "]\n}\n");

        Assert.Contains(expected, thrown.Message, StringComparison.Ordinal);
        Assert.Equal(3, thrown.Line);
        Assert.Equal(beforeValue.Length + 1, thrown.Column);
    }

    /// <summary>
    /// Two entries that normalize to the same folder are refused at the second; the key must be a list.
    /// </summary>
    [Fact]
    public void AFolderNamedTwiceOrAKeyThatIsNoListIsRefused()
    {
        var twice = ReadRefused(/*lang=json,strict*/ "{\n  \"excludeFolders\": [\"bin\", \"bin\\\\\"]\n}\n");
        var text = ReadRefused(/*lang=json,strict*/ "{\n  \"excludeFolders\": \"bin\"\n}\n");

        Assert.Equal("The excluded folder 'bin' is named twice.", twice.Message);
        Assert.Equal(2, twice.Line);
        Assert.Equal(29, twice.Column);
        Assert.Contains("wrong type", text.Message, StringComparison.Ordinal);
        Assert.Equal(2, text.Line);
    }

    /// <summary>
    /// The public normalization keeps a literal path or one under <c>**/</c>, with forward slashes and no trailing slash.
    /// </summary>
    /// <param name="folder">The folder as written.</param>
    /// <param name="expected">The folder as kept.</param>
    [Theory]
    [InlineData("bin", "bin")]
    [InlineData("src\\Generated\\", "src/Generated")]
    [InlineData("**/bin/", "**/bin")]
    [InlineData("**\\obj", "**/obj")]
    [InlineData("**/src/Old", "**/src/Old")]
    [InlineData(".config", ".config")]
    public void NormalizationKeepsALiteralOrAnyDepthPath(string folder, string expected)
    {
        Assert.Equal(expected, RuleSettings.NormalizeExcludedFolder(folder));
    }

    /// <summary>
    /// The public normalization refuses wrong syntax with an <see cref="ArgumentException" /> that names the folder.
    /// </summary>
    /// <param name="folder">The folder as written.</param>
    [Theory]
    [InlineData("")]
    [InlineData("/")]
    [InlineData("d:\\src")]
    [InlineData("src/..")]
    [InlineData("**")]
    [InlineData("**/**/bin")]
    [InlineData((string)null)]
    public void NormalizationRefusesWrongSyntax(string folder)
    {
        var thrown = (ArgumentException)null;

        try
        {
            RuleSettings.NormalizeExcludedFolder(folder);
        }
        catch(ArgumentException exception)
        {
            thrown = exception;
        }

        Assert.NotNull(thrown);
        Assert.Null(thrown.ParamName);
        Assert.StartsWith("The excluded folder", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The folders set in code are normalized, survive every other change, and count in the read-back comparison.
    /// </summary>
    [Fact]
    public void EveryOtherChangeKeepsTheFoldersAndTheComparisonSeesThem()
    {
        var settings = RulesFixture.Parse("{ \"rules\": [" + RulesFixture.BracedIfRule + "] }");
        var excluded = settings.WithExcludeFolders(_asWritten);
        var changed = excluded.WithStrictness(Strictness.For(StrictnessPreset.Strict)).WithStructure(StructureRules.None).WithEntries(excluded.Entries);

        Assert.Equal(_saved, excluded.ExcludeFolders);
        Assert.Equal(_saved, changed.ExcludeFolders);
        Assert.True(excluded.HasSameRulesAs(changed));
        Assert.False(excluded.HasSameRulesAs(excluded.WithExcludeFolders(_other)));
        Assert.False(excluded.HasSameRulesAs(settings));
        Assert.Equal("The excluded folder 'bin' is named twice.", Refusal(settings, _twice).Message);
        Assert.StartsWith("The excluded folders must be a list", Refusal(settings, null).Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A save of rules, strictness or structure keeps the folders: the full rewrite writes them normalized, the edits of
    /// one key leave their text as it was.
    /// </summary>
    [Fact]
    public void EverySaveKeepsTheFolders()
    {
        var written = "\"excludeFolders\": [\"generated\\\\code/\", \"**/bin\"]";

        using(var fixture = new RulesFixture("{ " + written + ", \"rules\": [" + RulesFixture.BracedIfRule + "], " + Structure + " }"))
        {
            Assert.Equal(ExitCode.Passed, fixture.Commands.Run("settings", "set", "strictness", "strict").ExitCode);
            Assert.Contains(written, fixture.SettingsText(), StringComparison.Ordinal);
            Assert.Equal(FoldersRequire, fixture.Settings().Requires);
            Assert.Equal(ExitCode.Passed, fixture.Commands.Run("structure", "set", "add-module", "web").ExitCode);
            Assert.Contains(written, fixture.SettingsText(), StringComparison.Ordinal);
            Assert.Equal(_saved, fixture.Settings().ExcludeFolders);
            Assert.Equal(FoldersRequire, fixture.Settings().Requires);

            Assert.Equal(ExitCode.Passed, fixture.Commands.Run("rules", "set", "TEAM010", "--title", "Changed title").ExitCode);
            var saved = fixture.Settings();

            Assert.Contains("\"excludeFolders\": [ \"generated/code\", \"**/bin\" ]", fixture.SettingsText(), StringComparison.Ordinal);
            Assert.Equal(_saved, saved.ExcludeFolders);
            Assert.Equal(StrictnessPreset.Strict, saved.Strictness.Preset);
            Assert.Equal(2, saved.Structure.Modules.Count);
            Assert.Equal(FoldersRequire, saved.Requires);
        }
    }

    /// <summary>
    /// A list of folders requires the first release that reads the key; no list or an empty one requires nothing, and a
    /// higher requires is kept as it is.
    /// </summary>
    [Fact]
    public void AListOfFoldersRequiresTheFirstReleaseThatReadsIt()
    {
        var reader = new SettingsReader(Languages());
        var none = RulesFixture.Parse(/*lang=json,strict*/ "{ \"rules\": [] }");
        var higher = RulesFixture.Parse(/*lang=json,strict*/ "{ \"requires\": \"1.0.0.99\", \"rules\": [] }").WithExcludeFolders(_saved);
        var written = new SettingsWriter("\n").Write(higher, reader.HigherFeatureVersion(higher));

        Assert.Null(reader.HigherFeatureVersion(none));
        Assert.Null(reader.HigherFeatureVersion(none.WithExcludeFolders(Array.Empty<string>())));
        Assert.Equal(FoldersRequire, reader.HigherFeatureVersion(none.WithExcludeFolders(_saved)));
        Assert.Null(reader.HigherFeatureVersion(higher));
        Assert.Equal("1.0.0.99", RulesFixture.Parse(written).Requires);
    }

    /// <summary>
    /// A shared rule file holds rules only: excluded folders belong to the repository's own file.
    /// </summary>
    [Fact]
    public void ASharedRuleFileRefusesExcludedFolders()
    {
        using(var fixture = new RulesFixture($"{{ \"extends\": [\"{Shared}\"], \"rules\": [] }}"))
        {
            fixture.Write(Shared, /*lang=json,strict*/ "{ \"excludeFolders\": [\"bin\"], \"rules\": [] }\n");
            var file = new SettingsFile(new SystemFileSystem(), new SettingsReader(Languages()));
            var thrown = (SettingsException)null;

            try
            {
                file.Read(fixture.SettingsPath);
            }
            catch(SettingsException exception)
            {
                thrown = exception;
            }

            Assert.NotNull(thrown);
            Assert.Contains("'excludeFolders' belongs in the repository's commitfence.json", thrown.Message, StringComparison.Ordinal);
        }
    }

    private static string RequiredFromThisBuild()
    {
        var own = ProductVersion.TryParseOwn(new ProductInfoService().Version);

        return own.CompareTo(ProductVersion.TryParse(FirstRelease)) < 0 ? own.ToString() : FirstRelease;
    }

    private static List<ILanguage> Languages()
    {
        return new List<ILanguage> { new CSharpLanguage(new FakeDotnet(), new SystemFileSystem()) };
    }

    private static SettingsException ReadRefused(string text)
    {
        var thrown = (SettingsException)null;

        try
        {
            RulesFixture.Parse(text);
        }
        catch(SettingsException exception)
        {
            thrown = exception;
        }

        Assert.NotNull(thrown);
        return thrown;
    }

    private static ArgumentException Refusal(RuleSettings settings, IReadOnlyList<string> folders)
    {
        try
        {
            settings.WithExcludeFolders(folders);
        }
        catch(ArgumentException exception)
        {
            return exception;
        }

        throw new InvalidOperationException("The folders were not refused.");
    }
}