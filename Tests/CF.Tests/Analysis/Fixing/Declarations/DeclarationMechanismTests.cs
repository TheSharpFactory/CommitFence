using System.Collections.Generic;
using CF.Analysis.Fixing;
using CF.Analysis.Fixing.Declarations;
using CF.Core.Rules;
using CF.Tests.CodeGeneration;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// The mechanism that reads a declaration into the model, proves it and places only what differs, shown with words made up for
/// the test: it is the same for every word.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class DeclarationMechanismTests
{
    /// <summary>
    /// A new word is one small class: the mechanism writes the keyword it stands for in the place of the person's text.
    /// </summary>
    [Fact]
    public void ANewWordNeedsNothingButItsOwnClass()
    {
        var text = Lines("public class A", "{", "}");
        var expected = Lines("public partial class A", "{", "}");

        var fixedCode = Fix(FileOf(text), PartialRule(), CatalogWith(new StubPartialWord(false)));

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// A value that would change a token the word does not stand for is not written, and the reason names the value and the token.
    /// </summary>
    [Fact]
    public void AValueThatWouldChangeAnotherTokenIsNotWritten()
    {
        var text = Lines("public class A", "{", "}");

        var fixedCode = Fix(FileOf(text), PartialRule(), CatalogWith(new StubPartialWord(true)));

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("writing `true` would also change `static`", fixedCode.NotFixed[0].Reason);
    }

    private static RuleDefinition PartialRule()
    {
        var require = Conditions(Condition("isPartial", Comparison.Is, Flag(true)));

        return Requiring("T-A", "class", NoConditions, require);
    }

    private static WriterCatalog CatalogWith(IDeclarationWord word)
    {
        var types = DeclarationWriters.Types();
        var words = new List<IDeclarationWord> { word };
        var writers = new List<IPropertyWriter>(DeclarationWriters.Create(types, words));

        return CatalogOf(writers.ToArray(), PlainForms());
    }
}