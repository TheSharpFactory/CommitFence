using CF.Analysis;
using CF.Tests.CodeGeneration;
using Xunit;
using static CF.Tests.Analysis.Fixing.Declarations.DeclarationFixSupport;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// The word modifiers, which a class, a method, a field and a property have: the texts the model writes when exactly one of the
/// access, static, readonly, the inheritance modifier or partial changes, chosen only when one of them meets the rule.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class ModifiersWordTests
{
    /// <summary>
    /// A class that writes no modifier is made sealed, the one text that meets the rule, and the sentence says what it means.
    /// </summary>
    [Fact]
    public void AClassIsSealedWhenSealedIsTheOnlyTextThatMeetsTheRule()
    {
        var text = Lines("class A", "{", "}");

        var fixedCode = Fix(text, ModifiersMatching("T-A", "class", "*sealed*"));

        Assert.Equal(Lines("sealed class A", "{", "}"), fixedCode.Text);
        Assert.Equal(new string[] { "This changes the class `A` from no modifier to `sealed`. No class can inherit from it." }, fixedCode.Changes);
    }

    /// <summary>
    /// A class is made abstract, and the sentence says it can no longer be created with new.
    /// </summary>
    [Fact]
    public void AClassIsMadeAbstractWithTheSentenceAboutNew()
    {
        var text = Lines("public class A", "{", "}");

        var fixedCode = Fix(text, ModifiersMatching("T-A", "class", "*abstract*"));

        Assert.Equal(Lines("public abstract class A", "{", "}"), fixedCode.Text);
        Assert.Equal(new string[] { "This changes the class `A` from `public` to `public abstract`. It can no longer be created with new." }, fixedCode.Changes);
    }

    /// <summary>
    /// A field is made readonly, and the sentence says what may stop compiling.
    /// </summary>
    [Fact]
    public void AFieldIsMadeReadonlyWithItsSentence()
    {
        var text = Lines("class A", "{", "    private int _count;", "}");

        var fixedCode = Fix(text, ModifiersMatching("T-A", "field", "*readonly*"));

        Assert.Equal(Lines("class A", "{", "    private readonly int _count;", "}"), fixedCode.Text);
        Assert.Equal(
            new string[] { "This changes the field `_count` from `private` to `private readonly`. Code that assigns it outside a constructor may stop compiling." },
            fixedCode.Changes);
    }

    /// <summary>
    /// A field goes from one per object to one for all objects, and back, each with its own sentence; readonly taken away has none.
    /// </summary>
    [Fact]
    public void AFieldBecomesStaticAndStopsBeingStaticAndReadonlyIsTakenAwayWithTheirSentences()
    {
        var plain = Lines("class A", "{", "    private int _currentUser;", "}");
        var shared = Lines("class A", "{", "    private static int _currentUser;", "}");
        var constant = Lines("class A", "{", "    private readonly int _count;", "}");

        var made = Fix(plain, ModifiersMatching("T-A", "field", "*static*"));
        var undone = Fix(shared, ForbiddingModifiersMatching("T-B", "field", "*static*"));
        var writable = Fix(constant, ForbiddingModifiersMatching("T-C", "field", "*readonly*"));

        Assert.Equal(shared, made.Text);
        Assert.Equal(
            new string[] { "This changes the field `_currentUser` from `private` to `private static`. This makes `_currentUser` one field shared by all objects." },
            made.Changes);
        Assert.Equal(plain, undone.Text);
        Assert.Equal(
            new string[] { "This changes the field `_currentUser` from `private static` to `private`. Each object gets its own value." },
            undone.Changes);
        Assert.Equal(Lines("class A", "{", "    private int _count;", "}"), writable.Text);
        Assert.Equal(new string[] { "This changes the field `_count` from `private readonly` to `private`." }, writable.Changes);
    }

    /// <summary>
    /// A method that the rule forbids to be static loses static, the one text that does not match, and the sentence warns about its callers.
    /// </summary>
    [Fact]
    public void AForbiddingRuleTakesStaticOffAMethodWithItsSentence()
    {
        var text = Lines("class A", "{", "    public static void M()", "    {", "    }", "}");

        var fixedCode = Fix(text, ForbiddingModifiersMatching("T-A", "method", "*static*"));

        Assert.Equal(Lines("class A", "{", "    public void M()", "    {", "    }", "}"), fixedCode.Text);
        Assert.Equal(new string[] { "This changes the method `M` from `public static` to `public`. Code that uses it may have to change." }, fixedCode.Changes);
    }

    /// <summary>
    /// A property is made virtual, and the sentence says a derived class can replace it.
    /// </summary>
    [Fact]
    public void APropertyIsMadeVirtualWithItsSentence()
    {
        var text = Lines("class A", "{", "    public int Count { get; set; }", "}");

        var fixedCode = Fix(text, ModifiersMatching("T-A", "property", "*virtual*"));

        Assert.Equal(Lines("class A", "{", "    public virtual int Count { get; set; }", "}"), fixedCode.Text);
        Assert.Equal(new string[] { "This changes the property `Count` from `public` to `public virtual`. A derived class can replace it." }, fixedCode.Changes);
    }

    /// <summary>
    /// A class stops being abstract, with the sentence of any other inheritance modifier, and is made partial through the modifiers
    /// with the first sentence only.
    /// </summary>
    [Fact]
    public void AClassStopsBeingAbstractAndIsMadePartialThroughTheModifiers()
    {
        var abstractText = Lines("public abstract class A", "{", "}");
        var plainText = Lines("public class A", "{", "}");

        var notAbstract = Fix(abstractText, Value("T-A", "class", "modifiers", Text("public")));
        var partial = Fix(plainText, ModifiersMatching("T-B", "class", "*partial*"));

        Assert.Equal(plainText, notAbstract.Text);
        Assert.Equal(
            new string[] { "This changes the class `A` from `public abstract` to `public`. The compiler decides whether the base class allows it." },
            notAbstract.Changes);
        Assert.Equal(Lines("public partial class A", "{", "}"), partial.Text);
        Assert.Equal(new string[] { "This changes the class `A` from `public` to `public partial`." }, partial.Changes);
    }

    /// <summary>
    /// A rule met by two texts, protected and private protected, is not decided: the person is told both.
    /// </summary>
    [Fact]
    public void ARuleMetByTwoTextsIsNotDecidedAndNamesBoth()
    {
        var text = Lines("class A", "{", "    public void M()", "    {", "    }", "}");

        var fixedCode = Fix(text, ModifiersMatching("T-A", "method", "*protected"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("`modifiers` can become `protected` or `private protected`, and the rule does not say which", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A rule that asks for async is never met: async is not offered, and with many values the reason does not list them.
    /// </summary>
    [Fact]
    public void ARuleThatAsksForAsyncGetsNoFixAndTheShortReason()
    {
        var text = Lines("class A", "{", "    public void M()", "    {", "    }", "}");

        var fixedCode = Fix(text, ModifiersMatching("T-A", "method", "*async*"));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.StartsWith("no value a fix can give `modifiers` here meets the rule; the rule asks: ", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// The text of an async method keeps async whatever else changes, and the keyword itself is never taken away or added.
    /// </summary>
    [Fact]
    public void AnAsyncMethodKeepsItsAsyncWhenAnotherModifierChanges()
    {
        var text = Lines("class A", "{", "    public async Task M()", "    {", "    }", "}");

        var fixedCode = Fix(text, ModifiersMatching("T-A", "method", "*static*"));

        Assert.Equal(Lines("class A", "{", "    public static async Task M()", "    {", "    }", "}"), fixedCode.Text);
        Assert.Equal(
            new string[] { "This changes the method `M` from `public async` to `public static async`. Code that uses it may have to change." },
            fixedCode.Changes);
    }
    /// <summary>
    /// The texts the writer of the model gives, new before readonly and async at the end, are values the word can give anywhere,
    /// and each is fixed on a small text.
    /// </summary>
    [Fact]
    public void ATextWithNewBeforeReadonlyAndATextWithAsyncAreValuesTheWordCanGive()
    {
        var newReadonly = Value("T-A", "field", "modifiers", Text("public new readonly"));
        var staticAsync = Value("T-B", "method", "modifiers", Text("public static async"));

        var field = Fix(Lines("class A", "{", "    public new int _x;", "}"), newReadonly);
        var method = Fix(Lines("class A", "{", "    public async Task M()", "    {", "    }", "}"), staticAsync);

        Assert.True(CodeAnalyzer.CanFix(newReadonly));
        Assert.True(CodeAnalyzer.CanFix(staticAsync));
        Assert.Equal(Lines("class A", "{", "    public new readonly int _x;", "}"), field.Text);
        Assert.Empty(field.NotFixed);
        Assert.Equal(Lines("class A", "{", "    public static async Task M()", "    {", "    }", "}"), method.Text);
        Assert.Empty(method.NotFixed);
    }

    /// <summary>
    /// Writing the access a member has by default is not a change: no sentence, and it is the value chosen over one that changes
    /// the program.
    /// </summary>
    [Fact]
    public void WritingTheDefaultAccessThroughTheModifiersHasNoSentenceAndIsChosen()
    {
        var text = Lines("class A", "{", "    int _count;", "}");
        var expected = Lines("class A", "{", "    private int _count;", "}");

        var exact = Fix(text, Value("T-A", "field", "modifiers", Text("private")));
        var oneOf = Fix(text, ModifiersOneOf("T-B", "field", "private", "public"));

        Assert.Equal(expected, exact.Text);
        Assert.Empty(exact.Changes);
        Assert.Equal(expected, oneOf.Text);
        Assert.Empty(oneOf.Changes);
        Assert.Empty(oneOf.NotFixed);
    }
}