using CF.Tests.CodeGeneration;
using Xunit;
using static CF.Tests.Analysis.Fixing.Declarations.DeclarationFixSupport;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// The words isPartial, which a class and a method have, and isOverride, which a method and a property have: the value the
/// declaration does not have, with the sentences of the change.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class PartialAndOverrideWordTests
{
    /// <summary>
    /// A class is made partial, and the sentence says only the change.
    /// </summary>
    [Fact]
    public void AClassIsMadePartialWithTheFirstSentenceOnly()
    {
        var text = Lines("class A", "{", "}");

        var fixedCode = Fix(text, Value("T-A", "class", "isPartial", Flag(true)));

        Assert.Equal(Lines("partial class A", "{", "}"), fixedCode.Text);
        Assert.Equal(new string[] { "This changes the class `A` from no modifier to `partial`." }, fixedCode.Changes);
    }

    /// <summary>
    /// A class stops being partial, and the second sentence warns about the parts in other files.
    /// </summary>
    [Fact]
    public void AClassThatStopsBeingPartialHasTheSentenceAboutOtherParts()
    {
        var text = Lines("public partial class A", "{", "}");

        var fixedCode = Fix(text, Value("T-A", "class", "isPartial", Flag(false)));

        Assert.Equal(Lines("public class A", "{", "}"), fixedCode.Text);
        Assert.Equal(
            new string[] { "This changes the class `A` from `public partial` to `public`. A part of it in another file may stop compiling." },
            fixedCode.Changes);
    }

    /// <summary>
    /// A method is left alone in both directions: the model writes a partial method with a semicolon and no access, and a method
    /// with a body with a body, so making it partial or not would change another token, and the reason names it.
    /// </summary>
    [Fact]
    public void AMethodIsNeverMadePartialNorTakenOutOfBeingPartialBecauseAnotherTokenWouldChange()
    {
        var plain = Lines("class A", "{", "    void M()", "    {", "    }", "}");
        var withAccess = Lines("class A", "{", "    public void M()", "    {", "    }", "}");
        var declared = Lines("partial class A", "{", "    partial void M();", "}");

        var plainFixed = Fix(plain, Value("T-A", "method", "isPartial", Flag(true)));
        var accessFixed = Fix(withAccess, Value("T-B", "method", "isPartial", Flag(true)));
        var declaredFixed = Fix(declared, Value("T-C", "method", "isPartial", Flag(false)));

        Assert.Equal(plain, plainFixed.Text);
        Assert.Equal("writing `true` would also change `;`", plainFixed.NotFixed[0].Reason);
        Assert.Equal(withAccess, accessFixed.Text);
        Assert.Equal("writing `true` would also change `public`", accessFixed.NotFixed[0].Reason);
        Assert.Equal(declared, declaredFixed.Text);
        Assert.Equal("writing `false` would also change `;`", declaredFixed.NotFixed[0].Reason);
    }

    /// <summary>
    /// A partial method that writes an access, as the language allows when it has a body or is extended, is left alone: the model
    /// does not write the access of a partial method, and the reason names it.
    /// </summary>
    [Fact]
    public void APartialMethodTheModelCannotWriteBackIsLeftAlone()
    {
        var text = Lines("partial class A", "{", "    public partial int M();", "}");

        var fixedCode = Fix(text, Value("T-A", "method", "isPartial", Flag(false)));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("a fix would not write `public` back", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A method that is not an override is made one, and the compiler is left to say whether the base class allows it.
    /// </summary>
    [Fact]
    public void AMethodIsMadeAnOverrideWithTheSentenceAboutTheBaseClass()
    {
        var text = Lines("class A : B", "{", "    public string Name()", "    {", "        return \"\";", "    }", "}");
        var expected = Lines("class A : B", "{", "    public override string Name()", "    {", "        return \"\";", "    }", "}");

        var fixedCode = Fix(text, Value("T-A", "method", "isOverride", Flag(true)));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(
            new string[] { "This changes the method `Name` from `public` to `public override`. The compiler decides whether the base class allows it." },
            fixedCode.Changes);
    }

    /// <summary>
    /// A method that is override alone stops being one.
    /// </summary>
    [Fact]
    public void AnOverrideMethodStopsBeingOneWithTheSentenceAboutTheBaseClass()
    {
        var text = Lines("class A : B", "{", "    public override string ToString()", "    {", "        return \"\";", "    }", "}");
        var expected = Lines("class A : B", "{", "    public string ToString()", "    {", "        return \"\";", "    }", "}");

        var fixedCode = Fix(text, Value("T-A", "method", "isOverride", Flag(false)));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(
            new string[] { "This changes the method `ToString` from `public override` to `public`. The compiler decides whether the base class allows it." },
            fixedCode.Changes);
    }

    /// <summary>
    /// A virtual method has another inheritance modifier, so override is not a value there and the method is left alone.
    /// </summary>
    [Fact]
    public void AVirtualMethodHasNoValueForOverrideAndIsLeftAlone()
    {
        var text = Lines("class A", "{", "    public virtual void M()", "    {", "    }", "}");

        var fixedCode = Fix(text, Value("T-A", "method", "isOverride", Flag(true)));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
    }

    /// <summary>
    /// A property is made an override and stops being one.
    /// </summary>
    [Fact]
    public void APropertyIsMadeAnOverrideAndStopsBeingOne()
    {
        var plain = Lines("class A : B", "{", "    public int Count { get; set; }", "}");
        var overridden = Lines("class A : B", "{", "    public override int Count { get; set; }", "}");

        var made = Fix(plain, Value("T-A", "property", "isOverride", Flag(true)));
        var undone = Fix(overridden, Value("T-B", "property", "isOverride", Flag(false)));

        Assert.Equal(overridden, made.Text);
        Assert.Equal(
            new string[] { "This changes the property `Count` from `public` to `public override`. The compiler decides whether the base class allows it." },
            made.Changes);
        Assert.Equal(plain, undone.Text);
        Assert.Equal(
            new string[] { "This changes the property `Count` from `public override` to `public`. The compiler decides whether the base class allows it." },
            undone.Changes);
    }
}