using CF.Core.Code;
using CF.Languages.CSharp.Reader;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>Checks that a documentation comment under an attribute counts as the documentation of what it describes.</summary>
public sealed class DocumentationUnderAttributeTests
{
    [Theory]
    [InlineData("class", 2)]
    [InlineData("method", 6)]
    public void SeesADocumentationCommentBetweenTheAttributeAndTheDeclaration(string type, int commentLine)
    {
        const string source = """
            [Serializable]
            /// <summary>The class.</summary>
            public class C
            {
                [Fact]
                /// <summary>The method.</summary>
                public void M() { }
            }
            """;
        var artifacts = new CSharpCodeReader().Read(new CodeFile("src/C.cs", "csharp", source));

        var artifact = Assert.Single(artifacts, candidate => candidate.Type == type);

        Assert.True(artifact.FindProperty("documentationPresent")?.Value.Flag);
        var zone = Assert.IsType<SourceSpan>(artifact.Reach.Documentation);

        Assert.Equal(commentLine, zone.StartLine);
        Assert.Equal(commentLine, zone.EndLine);
    }
}