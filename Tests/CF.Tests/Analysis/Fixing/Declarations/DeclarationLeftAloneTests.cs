using System;
using CF.Analysis.Fixing;
using CF.Analysis.Fixing.Declarations;
using CF.Core.Code;
using CF.Tests.CodeGeneration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;
using static CF.Tests.Analysis.Fixing.Declarations.DeclarationFixSupport;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// What the model cannot write back is not touched: the place is left alone, and the reason names the token.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class DeclarationLeftAloneTests
{
    /// <summary>
    /// A declaration with a token the model has no member for, or that its writer does not write, is left as it is, with the
    /// reason that names the token.
    /// </summary>
    /// <param name="artifactType">The type of the declaration the rule is about.</param>
    /// <param name="text">The file, with the declaration.</param>
    /// <param name="access">The access the rule requires.</param>
    /// <param name="reason">The reason the declaration is left alone.</param>
    [Theory]
    [InlineData("method", "class A : System.IDisposable\n{\n    void System.IDisposable.Dispose()\n    {\n    }\n}\n", "public", "an access modifier cannot be written here: an explicit interface implementation has none")]
    [InlineData("method", "interface I\n{\n    void M();\n}\n", "public", "a member of an interface is left alone")]
    [InlineData("constructor", "class A\n{\n    static A()\n    {\n    }\n}\n", "public", "writing `public` would change nothing here")]
    [InlineData("field", "class A\n{\n    [Obsolete] int _x;\n}\n", "private", "a fix would not write `[Obsolete]` back")]
    [InlineData("method", "class A\n{\n    unsafe void M()\n    {\n    }\n}\n", "private", "a fix cannot write `unsafe` back")]
    [InlineData("method", "class A\n{\n    public sealed override string ToString()\n    {\n        return \"\";\n    }\n}\n", "private", "a fix cannot write `override` back")]
    [InlineData("class", "class A(int id)\n{\n}\n", "internal", "a fix cannot write `(int id)` back")]
    [InlineData("field", "class A\n{\n    int x, y;\n}\n", "private", "a fix cannot write `, y` back")]
    [InlineData("method", "partial class A\n{\n    public partial int M();\n}\n", "private", "a fix would not write `public` back")]
    [InlineData("property", "class A\n{\n    int this[int i]\n    {\n        get { return i; }\n    }\n}\n", "private", "this kind of declaration cannot be fixed automatically")]
    [InlineData("method", "class A\n{\n    async ValueTask<int> M()\n    {\n        return 0;\n    }\n}\n", "private", "a fix would write `Task` where the code has `ValueTask`")]
    public void ADeclarationTheModelCannotWriteBackIsLeftAloneWithItsReason(string artifactType, string text, string access, string reason)
    {
        var fixedCode = Fix(text, Access("T-A", artifactType, access));

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(reason, fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A record is another kind of declaration than a class: the writer of a class leaves it alone.
    /// </summary>
    [Fact]
    public void ARecordIsAnotherKindOfDeclarationAndIsLeftAlone()
    {
        var text = "record R\n{\n}\n";
        var record = FirstRecordOf(CSharpSyntaxTree.ParseText(text, cancellationToken: TestContext.Current.CancellationToken));
        var place = new Place(ArtifactOf("class"), text, record);
        var writer = new DeclarationWriter(new ClassDeclarationType(), new WrittenAccessWord());

        var reached = writer.ReachableAt(place, Array.Empty<PropertyValue>());

        Assert.Empty(reached.Values);
        Assert.Equal("this kind of declaration cannot be fixed automatically", reached.Reason);
    }

    private static RecordDeclarationSyntax FirstRecordOf(SyntaxTree tree)
    {
        foreach(var node in tree.GetRoot().DescendantNodes())
        {
            if(node is RecordDeclarationSyntax record)
                return record;
        }

        return null;
    }
}