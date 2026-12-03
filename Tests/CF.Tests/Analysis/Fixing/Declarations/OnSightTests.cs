using CF.Core.Rules;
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
    [InlineData("class", "public class A\n{\n}\n", "public virtual", "`virtual` cannot be written here: a class cannot be virtual")]
    [InlineData("class", "public class A\n{\n}\n", "public override", "`override` cannot be written here: a class cannot be override")]
    [InlineData("class", "public class A\n{\n}\n", "public new", "`new` cannot be written here: only a class inside another type can be new")]
    [InlineData("class", "public sealed class A\n{\n}\n", "public static sealed", "`sealed` cannot be written here: a static class cannot be sealed")]
    [InlineData("class", "public static class A\n{\n}\n", "public static sealed", "`sealed` cannot be written here: a static class cannot be sealed")]
    [InlineData("method", "record R\n{\n    void M()\n    {\n    }\n}\n", "virtual", "`virtual` cannot be written here: a private method cannot be virtual")]
    [InlineData("method", "record R : B\n{\n    void M()\n    {\n    }\n}\n", "override", "`override` cannot be written here: a private method cannot be override")]
    [InlineData("method", "public static class E\n{\n    extension(string text)\n    {\n        void M()\n        {\n        }\n    }\n}\n", "virtual", "`virtual` cannot be written here: a private method cannot be virtual")]
    [InlineData("property", "record R\n{\n    public int Count { get; set; }\n}\n", "public abstract", "`abstract` cannot be written here: the record around it is not abstract")]
    [InlineData("property", "struct S\n{\n    public int Count { get; set; }\n}\n", "public abstract", "`abstract` cannot be written here: a property of a struct cannot be abstract")]
    [InlineData("property", "record struct S\n{\n    public int Count { get; set; }\n}\n", "public abstract", "`abstract` cannot be written here: a property of a record struct cannot be abstract")]
    [InlineData("method", "struct S\n{\n    public void M()\n    {\n    }\n}\n", "protected", "`protected` cannot be written here: a method of a struct cannot be protected")]
    [InlineData("field", "record struct S\n{\n    public int _x;\n}\n", "private protected", "`protected` cannot be written here: a field of a record struct cannot be protected")]
    [InlineData("method", "static class A\n{\n    public static void M()\n    {\n    }\n}\n", "protected static", "`protected` cannot be written here: a method of a static class cannot be protected")]
    [InlineData("method", "struct S\n{\n    public void M()\n    {\n    }\n}\n", "public virtual", "`virtual` cannot be written here: a method of a struct cannot be virtual")]
    [InlineData("method", "sealed class A\n{\n    public void M()\n    {\n    }\n}\n", "public virtual", "`virtual` cannot be written here: a method of a sealed class cannot be virtual")]
    [InlineData("property", "sealed record R\n{\n    public int Count { get; set; }\n}\n", "public virtual", "`virtual` cannot be written here: a property of a sealed record cannot be virtual")]
    [InlineData("method", "static class A\n{\n    public void M()\n    {\n    }\n}\n", "public virtual", "`virtual` cannot be written here: a method of a static class cannot be virtual")]
    [InlineData("property", "abstract class A\n{\n    public int Count { get; set; } = 5;\n}\n", "public abstract", "`abstract` cannot be written here: a property that has an initializer cannot be abstract")]
    [InlineData("property", "abstract class A\n{\n    public int Count { get; private set; }\n}\n", "public abstract", "`abstract` cannot be written here: a property that has a private accessor cannot be abstract")]
    [InlineData("method", "static class A\n{\n    public static void M()\n    {\n    }\n}\n", "public", "`static` cannot be taken away here: a method of a static class must be static")]
    public void AKeywordTheLanguageForbidsOnSightIsLeftAloneWithItsReason(string artifactType, string text, string modifiers, string reason)
    {
        var fixedCode = Fix(text, Value("T-A", artifactType, "modifiers", Text(modifiers)));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(reason, fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// An access asked where C# allows none, on an explicit interface implementation or on a class written with file, is never
    /// written: the place is left alone with why.
    /// </summary>
    /// <param name="artifactType">The type of the declaration the rule is about.</param>
    /// <param name="text">The file, with the declaration.</param>
    /// <param name="access">The access the rule requires.</param>
    /// <param name="reason">The reason the declaration is left alone.</param>
    [Theory]
    [InlineData("method", "class A : IDisposable\n{\n    void IDisposable.Dispose()\n    {\n    }\n}\n", "private", "an access modifier cannot be written here: an explicit interface implementation has none")]
    [InlineData("property", "class A : IGauge\n{\n    int IGauge.Value { get; }\n}\n", "public", "an access modifier cannot be written here: an explicit interface implementation has none")]
    [InlineData("property", "class A : IList\n{\n    object IList.this[int index]\n    {\n        get { return null; }\n    }\n}\n", "private", "an access modifier cannot be written here: an explicit interface implementation has none")]
    [InlineData("class", "file class Helper\n{\n}\n", "internal", "an access modifier cannot be written here: a class written with `file` has none")]
    public void AnAccessWhereCSharpAllowsNoneIsLeftAloneWithWhy(string artifactType, string text, string access, string reason)
    {
        var fixedCode = Fix(text, Access("T-A", artifactType, access));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(reason, fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A modifiers text that holds an access is left alone with the same sentence where C# allows none; a text without an access
    /// keeps the reason the model gives.
    /// </summary>
    /// <param name="artifactType">The type of the declaration the rule is about.</param>
    /// <param name="text">The file, with the declaration.</param>
    /// <param name="modifiers">The modifiers the rule requires.</param>
    /// <param name="reason">The reason the declaration is left alone.</param>
    [Theory]
    [InlineData("method", "class A : IDisposable\n{\n    void IDisposable.Dispose()\n    {\n    }\n}\n", "public", "an access modifier cannot be written here: an explicit interface implementation has none")]
    [InlineData("class", "file static class Helper\n{\n}\n", "internal static", "an access modifier cannot be written here: a class written with `file` has none")]
    [InlineData("class", "file class Helper\n{\n}\n", "file static", "a fix cannot write `file` back")]
    public void ModifiersWithAnAccessWhereCSharpAllowsNoneAreLeftAloneWithWhy(string artifactType, string text, string modifiers, string reason)
    {
        var fixedCode = Fix(text, Value("T-A", artifactType, "modifiers", Text(modifiers)));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(reason, fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A rule that asks for any access but none names no value; on an explicit interface implementation it is left alone with
    /// the same sentence.
    /// </summary>
    [Fact]
    public void AnyAccessButNoneIsLeftAloneOnAnExplicitInterfaceImplementation()
    {
        var text = Lines("class A : IDisposable", "{", "    void IDisposable.Dispose()", "    {", "    }", "}");
        var rule = Requiring("T-A", "method", NoConditions, Conditions(Condition("writtenAccess", Comparison.IsNot, Text("none"))));

        var fixedCode = Fix(text, rule);

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("an access modifier cannot be written here: an explicit interface implementation has none", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// The access a member writes is checked like every other modifier: the access that would make it virtual, override or abstract
    /// private is left alone with the sentence of the list, whether it is written private or taken away.
    /// </summary>
    /// <param name="text">The file, with the declaration.</param>
    /// <param name="access">The access the rule requires.</param>
    /// <param name="reason">The reason the declaration is left alone.</param>
    [Theory]
    [InlineData("class A\n{\n    public virtual void M()\n    {\n    }\n}\n", "private", "`virtual` cannot be written here: a private method cannot be virtual")]
    [InlineData("class A\n{\n    public virtual void M()\n    {\n    }\n}\n", "none", "`virtual` cannot be written here: a private method cannot be virtual")]
    [InlineData("class A : B\n{\n    public override void M()\n    {\n    }\n}\n", "private", "`override` cannot be written here: a private method cannot be override")]
    [InlineData("class A : B\n{\n    public override void M()\n    {\n    }\n}\n", "none", "`override` cannot be written here: a private method cannot be override")]
    [InlineData("abstract class A\n{\n    public abstract void M();\n}\n", "private", "`abstract` cannot be written here: a private method cannot be abstract")]
    [InlineData("abstract class A\n{\n    public abstract void M();\n}\n", "none", "`abstract` cannot be written here: a private method cannot be abstract")]
    public void AnAccessThatWouldMakeAVirtualOverrideOrAbstractMemberPrivateIsLeftAloneWithTheSentenceOfTheList(string text, string access, string reason)
    {
        var fixedCode = Fix(text, Access("T-A", "method", access));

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
    /// A type inside a static class may be protected, though a member of it may not: the language allows it, so it is written.
    /// </summary>
    [Fact]
    public void ATypeInsideAStaticClassIsWrittenProtected()
    {
        var text = Lines("static class A", "{", "    class C", "    {", "    }", "}");

        var fixedCode = Fix(text, Value("T-A", "class", "modifiers", Text("protected")));

        Assert.Equal(Lines("static class A", "{", "    protected class C", "    {", "    }", "}"), fixedCode.Text);
        Assert.Equal(new int[] { 3 }, fixedCode.Fixed);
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