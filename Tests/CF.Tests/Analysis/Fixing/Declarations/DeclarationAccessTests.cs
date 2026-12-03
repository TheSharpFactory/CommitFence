using CF.Tests.CodeGeneration;
using Xunit;
using static CF.Tests.Analysis.Fixing.Declarations.DeclarationFixSupport;
using static CF.Tests.Analysis.Fixing.FixRunSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// The access a class, a method, a constructor, a field and a property write, fixed through the artifact model: what the
/// values are, which keep the program, and the sentence of the ones that change it.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class DeclarationAccessTests
{
    /// <summary>
    /// The access a field writes is taken away, and written again, and the text is the one the person started with.
    /// </summary>
    [Fact]
    public void ADefaultAccessTakenAwayAndWrittenAgainGivesTheTextBack()
    {
        var text = Lines("class A", "{", "    private int _count;", "}");

        var withoutAccess = Fix(text, Access("T-A", "field", "none"));
        var withAccess = Fix(withoutAccess.Text, Access("T-B", "field", "private"));

        Assert.Equal(Lines("class A", "{", "    int _count;", "}"), withoutAccess.Text);
        Assert.Equal(new int[] { 3 }, withoutAccess.Fixed);
        Assert.Empty(withoutAccess.NotFixed);
        Assert.Empty(withoutAccess.Changes);
        Assert.Equal(text, withAccess.Text);
        Assert.Empty(withAccess.Changes);
    }

    /// <summary>
    /// A class in a namespace that writes no access gets the default of a type there, internal, which keeps the program.
    /// </summary>
    [Fact]
    public void AClassInANamespaceThatWritesNoAccessIsGivenInternal()
    {
        var text = Lines("namespace N", "{", "    class A", "    {", "    }", "}");
        var expected = Lines("namespace N", "{", "    internal class A", "    {", "    }", "}");

        var fixedCode = Fix(text, Access("T-A", "class", "internal"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// A method that writes no access is given private, the default of a member of a class.
    /// </summary>
    [Fact]
    public void AMethodThatWritesNoAccessIsGivenPrivate()
    {
        var text = Lines("class A", "{", "    void M()", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    private void M()", "    {", "    }", "}");

        var fixedCode = Fix(text, Access("T-A", "method", "private"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// A constructor that writes no access is given private, and keeps what follows its parameter list.
    /// </summary>
    [Fact]
    public void AConstructorThatWritesNoAccessIsGivenPrivate()
    {
        var text = Lines("class A", "{", "    A(int x) : this()", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    private A(int x) : this()", "    {", "    }", "}");

        var fixedCode = Fix(text, Access("T-A", "constructor", "private"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// A property that writes no access is given private, and its accessors are not touched.
    /// </summary>
    [Fact]
    public void APropertyThatWritesNoAccessIsGivenPrivate()
    {
        var text = Lines("class A", "{", "    int Count { get; set; } = 5;", "}");
        var expected = Lines("class A", "{", "    private int Count { get; set; } = 5;", "}");

        var fixedCode = Fix(text, Access("T-A", "property", "private"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// An access that changes what the program does is written, and the sentence says how.
    /// </summary>
    [Fact]
    public void AnAccessThatChangesTheProgramIsWrittenWithItsSentence()
    {
        var text = Lines("class A", "{", "    internal void Save()", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    public void Save()", "    {", "    }", "}");

        var fixedCode = Fix(text, Access("T-A", "method", "public"));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new string[] { "This changes the access of the method `Save` from internal to public." }, fixedCode.Changes);
    }

    /// <summary>
    /// A rule that accepts two accesses that both change the program leaves the choice to the person, naming both.
    /// </summary>
    [Fact]
    public void TwoAccessesThatBothChangeTheProgramAreNotChosenBetween()
    {
        var text = Lines("class A", "{", "    internal void Save()", "    {", "    }", "}");

        var fixedCode = Fix(text, AccessOneOf("T-A", "method", "public", "private"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("`writtenAccess` can become `public` or `private`, and the rule does not say which", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// Two keywords that make one access are taken out together, or put in place of each other, and the sentence names the
    /// access before and after.
    /// </summary>
    [Fact]
    public void TwoKeywordsOfOneAccessAreReplacedOrTakenOutTogether()
    {
        var text = Lines("class A", "{", "    protected internal int _x;", "    private protected int _y;", "}");

        var toPrivate = Fix(text, Access("T-A", "field", "private"));
        var toNone = Fix(toPrivate.Text, Access("T-B", "field", "none"));

        Assert.Equal(Lines("class A", "{", "    private int _x;", "    private int _y;", "}"), toPrivate.Text);
        Assert.Equal(
            new string[]
            {
                "This changes the access of the field `_x` from protected internal to private. Code that uses it from other files may stop compiling.",
                "This changes the access of the field `_y` from private protected to private. Code that uses it from other files may stop compiling."
            },
            toPrivate.Changes);
        Assert.Equal(Lines("class A", "{", "    int _x;", "    int _y;", "}"), toNone.Text);
        Assert.Empty(toNone.Changes);
    }

    /// <summary>
    /// A partial class has no access that keeps the program, because another part may say otherwise: writing the default is a
    /// change, and so is taking an access away, each with the sentence about the other part.
    /// </summary>
    [Fact]
    public void WritingTheDefaultOnAPartialClassIsAChangeWithTheSentenceAboutTheOtherPart()
    {
        var written = Fix(Lines("partial class Order", "{", "}"), Access("T-A", "class", "internal"));
        var takenAway = Fix(Lines("public partial class Order", "{", "}"), Access("T-B", "class", "none"));

        Assert.Equal(Lines("internal partial class Order", "{", "}"), written.Text);
        Assert.Equal(new string[] { "This writes `internal` on one part of the class `Order`. A part in another file must not write another access." }, written.Changes);
        Assert.Equal(Lines("partial class Order", "{", "}"), takenAway.Text);
        Assert.Equal(new string[] { "This takes `public` away from one part of the class `Order`. Another part must still write it, or the class becomes internal." }, takenAway.Changes);
    }
    /// <summary>
    /// A member of a record, and one of an extension block, is private when it writes no access: writing private or taking it away
    /// keeps the program, so there is no sentence.
    /// </summary>
    [Fact]
    public void ThePrivateDefaultOfARecordMemberAndOfAnExtensionBlockMemberIsNotAChange()
    {
        var record = Lines("record R", "{", "    void M()", "    {", "    }", "}");
        var block = Lines("public static class E", "{", "    extension(string text)", "    {", "        void M()", "        {", "        }", "    }", "}");

        var inRecord = Fix(record, Access("T-A", "method", "private"));
        var inBlock = Fix(block, Access("T-B", "method", "private"));
        var taken = Fix(inRecord.Text, Access("T-C", "method", "none"));

        Assert.Equal(Lines("record R", "{", "    private void M()", "    {", "    }", "}"), inRecord.Text);
        Assert.Empty(inRecord.Changes);
        Assert.Equal(Lines("public static class E", "{", "    extension(string text)", "    {", "        private void M()", "        {", "        }", "    }", "}"), inBlock.Text);
        Assert.Empty(inBlock.Changes);
        Assert.Equal(record, taken.Text);
        Assert.Empty(taken.Changes);
    }
}