using CF.Languages.CSharp.EditorConfig;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// Which files the pattern of an .editorconfig section names, by their paths relative to the folder of that file.
/// </summary>
public sealed class SectionPatternTests
{
    /// <summary>
    /// Alternatives without any folder name files at every depth. A folder in one alternative ties the other alternatives
    /// to the folder of the file as well.
    /// </summary>
    [Fact]
    public void FolderInOneAlternativeAnchorsEveryAlternative()
    {
        var anywhere = new SectionPattern("{a,b}.cs");
        var anchored = new SectionPattern("{src/a.cs,b.cs}");

        Assert.True(anywhere.Matches("a.cs"));
        Assert.True(anywhere.Matches("dir/sub/b.cs"));
        Assert.False(anywhere.Matches("dir/c.cs"));
        Assert.True(anchored.Matches("src/a.cs"));
        Assert.True(anchored.Matches("b.cs"));
        Assert.False(anchored.Matches("dir/b.cs"));
    }

    /// <summary>
    /// A slash that starts the section ties it to the folder of the file. A slash that starts an alternative is part of
    /// the path the alternative names, so it matches no relative path.
    /// </summary>
    [Fact]
    public void OnlyTheLeadingSlashOfTheSectionIsLeftOut()
    {
        var section = new SectionPattern("/{a,b}.cs");
        var alternative = new SectionPattern("{/a.cs,b.cs}");
        var twoSlashes = new SectionPattern("//File.cs");

        Assert.False(twoSlashes.Matches("File.cs"));
        Assert.True(section.Matches("a.cs"));
        Assert.True(section.Matches("b.cs"));
        Assert.False(section.Matches("dir/b.cs"));
        Assert.False(alternative.Matches("a.cs"));
        Assert.True(alternative.Matches("b.cs"));
        Assert.False(alternative.Matches("dir/b.cs"));
    }

    /// <summary>
    /// Alternatives inside an alternative name each of their folders.
    /// </summary>
    [Fact]
    public void NestedAlternativesNameEachFolder()
    {
        var pattern = new SectionPattern("src/{a,{b,c}/d}/File.cs");

        Assert.True(pattern.Matches("src/a/File.cs"));
        Assert.True(pattern.Matches("src/b/d/File.cs"));
        Assert.True(pattern.Matches("src/c/d/File.cs"));
        Assert.False(pattern.Matches("src/b/File.cs"));
    }

    /// <summary>
    /// A comma or a brace between brackets is one of the characters they accept and does not divide the alternatives.
    /// </summary>
    [Fact]
    public void CommasAndBracesBetweenBracketsDoNotDivideAlternatives()
    {
        var comma = new SectionPattern("{a[,_]b,c}.cs");
        var brace = new SectionPattern("{File[}],Other}.cs");
        var group = new SectionPattern("[{a,b}].cs");

        Assert.True(group.Matches(",.cs"));
        Assert.True(comma.Matches("a,b.cs"));
        Assert.True(comma.Matches("a_b.cs"));
        Assert.True(comma.Matches("c.cs"));
        Assert.True(brace.Matches("File}.cs"));
        Assert.True(brace.Matches("Other.cs"));
    }

    /// <summary>
    /// An escaped closing bracket is one of the characters and does not end the brackets, so a comma after it still
    /// belongs to them.
    /// </summary>
    [Fact]
    public void EscapedClosingBracketDoesNotEndTheBrackets()
    {
        var pattern = new SectionPattern(@"{a[\],]b,c}.cs");
        var single = new SectionPattern(@"File[\]].cs");

        Assert.True(pattern.Matches("c.cs"));
        Assert.False(pattern.Matches("]b.cs"));
        Assert.True(pattern.Matches("a]b.cs"));
        Assert.True(pattern.Matches("a,b.cs"));
        Assert.True(single.Matches("File].cs"));
        Assert.False(single.Matches(@"File\.cs"));
    }

    /// <summary>
    /// Brackets stand for exactly one of their characters or, after an exclamation mark, for one of any others, a slash
    /// included. A caret is an ordinary character, and so is a bracket when nothing closes it or when the two have nothing
    /// between them.
    /// </summary>
    [Fact]
    public void BracketsAreOneOfTheirCharacters()
    {
        var members = new SectionPattern("src/File[12].cs");
        var others = new SectionPattern("a[!b]c.cs");
        var caret = new SectionPattern("[^a].cs");
        var empty = new SectionPattern("[].cs");
        var unclosed = new SectionPattern("File[.cs");

        Assert.True(members.Matches("src/File2.cs"));
        Assert.False(members.Matches("src/File3.cs"));
        Assert.False(members.Matches("src/File12.cs"));
        Assert.True(others.Matches("dir/adc.cs"));
        Assert.True(others.Matches("a/c.cs"));
        Assert.False(others.Matches("abc.cs"));
        Assert.True(caret.Matches("^.cs"));
        Assert.True(caret.Matches("a.cs"));
        Assert.False(caret.Matches("b.cs"));
        Assert.True(empty.Matches("[].cs"));
        Assert.True(unclosed.Matches("File[.cs"));
    }

    /// <summary>
    /// A dash between two characters is a range with both its ends. Any other dash is an ordinary character, and a range
    /// in the wrong order leaves brackets that match nothing.
    /// </summary>
    [Fact]
    public void DashBetweenTwoCharactersIsARange()
    {
        var range = new SectionPattern("[a-c].cs");
        var others = new SectionPattern("[!a-c].cs");
        var afterRange = new SectionPattern("[a-c-e].cs");
        var atTheEnds = new SectionPattern("[-a-].cs");
        var escaped = new SectionPattern(@"[a\-c].cs");
        var reversed = new SectionPattern("[bc-a].cs");
        var othersReversed = new SectionPattern("[!c-a].cs");

        Assert.True(range.Matches("a.cs"));
        Assert.True(range.Matches("dir/c.cs"));
        Assert.False(range.Matches("d.cs"));
        Assert.False(range.Matches("B.cs"));
        Assert.True(others.Matches("d.cs"));
        Assert.False(others.Matches("b.cs"));
        Assert.True(afterRange.Matches("-.cs"));
        Assert.True(afterRange.Matches("e.cs"));
        Assert.False(afterRange.Matches("d.cs"));
        Assert.True(atTheEnds.Matches("-.cs"));
        Assert.True(atTheEnds.Matches("a.cs"));
        Assert.True(escaped.Matches("-.cs"));
        Assert.False(escaped.Matches("b.cs"));
        Assert.False(reversed.Matches("b.cs"));
        Assert.False(othersReversed.Matches("d.cs"));
    }

    /// <summary>
    /// A star stays within one folder, and the text on its two sides never shares a character. Without a slash the
    /// section names files at every depth, and case counts.
    /// </summary>
    [Fact]
    public void SingleStarStaysInOneFolder()
    {
        var anywhere = new SectionPattern("*.cs");
        var top = new SectionPattern("/File.cs");
        var folder = new SectionPattern("src/*.cs");
        var ends = new SectionPattern("src/File*e.cs");

        Assert.True(anywhere.Matches("File.cs"));
        Assert.True(anywhere.Matches("src/a/File.cs"));
        Assert.False(anywhere.Matches("src/File.csproj"));
        Assert.True(top.Matches("File.cs"));
        Assert.False(top.Matches("file.cs"));
        Assert.False(top.Matches("src/File.cs"));
        Assert.True(folder.Matches("src/File.cs"));
        Assert.False(folder.Matches("src/a/File.cs"));
        Assert.False(folder.Matches("other/src/File.cs"));
        Assert.True(ends.Matches("src/FileOne.cs"));
        Assert.False(ends.Matches("src/File.cs"));
    }

    /// <summary>
    /// Two stars cross folders. A slash after them is still a slash of the path.
    /// </summary>
    [Fact]
    public void DoubleStarCrossesFolders()
    {
        var files = new SectionPattern("src/**.cs");
        var nested = new SectionPattern("src/**/*.cs");

        Assert.True(files.Matches("src/File.cs"));
        Assert.True(files.Matches("src/a/File.cs"));
        Assert.False(files.Matches("tests/File.cs"));
        Assert.True(nested.Matches("src/a/File.cs"));
        Assert.True(nested.Matches("src/a/b/File.cs"));
        Assert.False(nested.Matches("src/File.cs"));
    }

    /// <summary>
    /// A question mark is exactly one character of a name, never a slash.
    /// </summary>
    [Fact]
    public void QuestionMarkIsOneCharacterOfAName()
    {
        var numbered = new SectionPattern("src/{a,{b,c}}/File?.cs");
        var middle = new SectionPattern("a?c.cs");

        Assert.True(numbered.Matches("src/c/File1.cs"));
        Assert.False(numbered.Matches("src/c/File.cs"));
        Assert.False(numbered.Matches("src/c/File12.cs"));
        Assert.True(middle.Matches("dir/abc.cs"));
        Assert.False(middle.Matches("a/c.cs"));
    }

    /// <summary>
    /// An escaped comma, brace, star, question mark or backslash is that character of the name.
    /// </summary>
    [Fact]
    public void EscapedCharactersBelongToTheName()
    {
        var comma = new SectionPattern(@"{a\,b,c}.cs");
        var braces = new SectionPattern(@"\{a,b\}.cs");
        var star = new SectionPattern(@"a\*.cs");
        var question = new SectionPattern(@"a\?.cs");
        var backslash = new SectionPattern(@"a\\*.cs");

        Assert.True(comma.Matches("a,b.cs"));
        Assert.True(comma.Matches("c.cs"));
        Assert.False(comma.Matches("b.cs"));
        Assert.True(braces.Matches("{a,b}.cs"));
        Assert.False(braces.Matches("a.cs"));
        Assert.True(star.Matches("a*.cs"));
        Assert.False(star.Matches("ab.cs"));
        Assert.True(question.Matches("a?.cs"));
        Assert.False(question.Matches("ab.cs"));
        Assert.True(backslash.Matches(@"a\b.cs"));
        Assert.False(backslash.Matches("a*.cs"));
    }

    /// <summary>
    /// Each alternative is read from the start of the path, not from where the one before it stopped, also when the path
    /// begins with the first text of both.
    /// </summary>
    [Fact]
    public void AlternativeDoesNotContinueTheOneBeforeIt()
    {
        var pattern = new SectionPattern("{src/*,/b.cs,tests/*.cs}");
        var sameStart = new SectionPattern("{src/*Tests.cs,src/File?.cs}");

        Assert.True(pattern.Matches("src/b.cs"));
        Assert.True(pattern.Matches("tests/b.cs"));
        Assert.False(pattern.Matches("src/a/b.cs"));
        Assert.False(sameStart.Matches("src/File12.cs"));
        Assert.True(sameStart.Matches("src/File1.cs"));
    }
}