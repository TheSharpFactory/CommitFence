using CF.Tests.CodeGeneration;
using Xunit;
using static CF.Tests.Analysis.Fixing.Declarations.DeclarationFixSupport;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// The word declaredAccess, which a class and a method have: each access the language allows at the place but the one the
/// declaration has now, written as the access the declaration writes.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class DeclaredAccessWordTests
{
    /// <summary>
    /// An internal class in a namespace is made public, and the sentences say the change and what it does to the access.
    /// </summary>
    [Fact]
    public void AnInternalClassInANamespaceIsMadePublicWithItsSentences()
    {
        var text = Lines("namespace N", "{", "    internal class A", "    {", "    }", "}");
        var expected = Lines("namespace N", "{", "    public class A", "    {", "    }", "}");

        var fixedCode = Fix(text, Value("T-A", "class", "declaredAccess", Text("public")));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(
            new string[] { "This changes the class `A` from `internal` to `public`. This changes the access of the class `A` from internal to public." },
            fixedCode.Changes);
    }

    /// <summary>
    /// A class in a namespace cannot be private, so no value reaches the rule and the class is left alone.
    /// </summary>
    [Fact]
    public void APrivateClassInANamespaceIsNotAValueAndTheClassIsLeftAlone()
    {
        var text = Lines("namespace N", "{", "    class A", "    {", "    }", "}");

        var fixedCode = Fix(text, Value("T-A", "class", "declaredAccess", Text("private")));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.StartsWith("`declaredAccess` can only become `public`; the rule asks: ", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A method that writes no access is private; asked to be public it writes it, and the sentence says it goes from no modifier.
    /// </summary>
    [Fact]
    public void AMethodThatWritesNoAccessIsMadePublicWithItsSentences()
    {
        var text = Lines("class A", "{", "    void M()", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    public void M()", "    {", "    }", "}");

        var fixedCode = Fix(text, Value("T-A", "method", "declaredAccess", Text("public")));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(
            new string[] { "This changes the method `M` from no modifier to `public`. This changes the access of the method `M` from private to public." },
            fixedCode.Changes);
    }

    /// <summary>
    /// A public method is made private: the access it has now is taken away from the values, and the new one is written.
    /// </summary>
    [Fact]
    public void APublicMethodIsMadePrivateWithItsSentences()
    {
        var text = Lines("class A", "{", "    public static void M()", "    {", "    }", "}");
        var expected = Lines("class A", "{", "    private static void M()", "    {", "    }", "}");

        var fixedCode = Fix(text, Value("T-A", "method", "declaredAccess", Text("private")));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(
            new string[]
            {
                "This changes the method `M` from `public static` to `private static`. This changes the access of the method `M` from public to private. Code that uses it from other files may stop compiling."
            },
            fixedCode.Changes);
    }

    /// <summary>
    /// A method with no access written and a private default is already private: asking for private offers nothing to change.
    /// </summary>
    [Fact]
    public void AMethodThatIsAlreadyPrivateByDefaultHasNoValueForPrivate()
    {
        var text = Lines("class A", "{", "    void M()", "    {", "    }", "}");

        var fixedCode = Fix(text, Value("T-A", "method", "declaredAccess", Text("private")));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
    }
}