using CF.Tests.CodeGeneration;
using Xunit;
using static CF.Tests.Analysis.Fixing.Declarations.DeclarationFixSupport;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// What C# forbids on sight is never written: the value is dropped and the place is left alone, with the keyword and why.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class OnSightTests
{
    /// <summary>
    /// A keyword the language forbids at the place is left alone, with the reason that names it.
    /// </summary>
    /// <param name="artifactType">The type of the declaration the rule is about.</param>
    /// <param name="text">The file, with the declaration.</param>
    /// <param name="modifiers">The modifiers the rule requires.</param>
    /// <param name="reason">The reason the declaration is left alone.</param>
    [Theory]
    [InlineData("method", "class A\n{\n    public void M()\n    {\n    }\n}\n", "public abstract", "`abstract` cannot be written here: a method that has a body cannot be abstract")]
    [InlineData("method", "abstract class A\n{\n    public int M() => 1;\n}\n", "public abstract", "`abstract` cannot be written here: a method that has a body cannot be abstract")]
    [InlineData("method", "class A\n{\n    public abstract void M();\n}\n", "public static abstract", "`abstract` cannot be written here: a static method cannot be abstract")]
    [InlineData("method", "class A\n{\n    private void M()\n    {\n    }\n}\n", "private virtual", "`virtual` cannot be written here: a private method cannot be virtual")]
    [InlineData("method", "class A\n{\n    void M()\n    {\n    }\n}\n", "virtual", "`virtual` cannot be written here: a private method cannot be virtual")]
    [InlineData("method", "class A\n{\n    public void M()\n    {\n    }\n}\n", "public sealed", "`sealed` cannot be written here: only a member that is an override can be sealed")]
    [InlineData("field", "class A\n{\n    public int _x;\n}\n", "public virtual", "`virtual` cannot be written here: a field cannot be virtual")]
    [InlineData("class", "class A : B\n{\n}\n", "static", "`static` cannot be written here: a static class has no base class and implements no interface")]
    [InlineData("property", "class A\n{\n    public int Count { get; set; }\n}\n", "public abstract", "`abstract` cannot be written here: the class around it is not abstract")]
    public void AKeywordTheLanguageForbidsOnSightIsLeftAloneWithItsReason(string artifactType, string text, string modifiers, string reason)
    {
        var fixedCode = Fix(text, Value("T-A", artifactType, "modifiers", Text(modifiers)));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(reason, fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// The same keyword is written where the language allows it: abstract on a member without a body, in an abstract class.
    /// </summary>
    [Fact]
    public void AnAbstractKeywordIsWrittenWhereTheLanguageAllowsIt()
    {
        var text = Lines("abstract class A", "{", "    public int Count { get; set; }", "}");

        var fixedCode = Fix(text, Value("T-A", "property", "modifiers", Text("public abstract")));

        Assert.Equal(Lines("abstract class A", "{", "    public abstract int Count { get; set; }", "}"), fixedCode.Text);
        Assert.Equal(
            new string[] { "This changes the property `Count` from `public` to `public abstract`. The compiler decides whether the base class allows it." },
            fixedCode.Changes);
    }

    /// <summary>
    /// override asked of a private method through isOverride is dropped on sight as well.
    /// </summary>
    [Fact]
    public void OverrideAskedOfAPrivateMethodIsLeftAlone()
    {
        var text = Lines("class A : B", "{", "    private void M()", "    {", "    }", "}");

        var fixedCode = Fix(text, Value("T-A", "method", "isOverride", Flag(true)));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("`override` cannot be written here: a private method cannot be override", fixedCode.NotFixed[0].Reason);
    }
}