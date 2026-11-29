using System.Collections.Generic;
using CF.Core.Code;
using CF.Languages.CSharp.Reader;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>Checks that a documentation comment under an attribute counts as the documentation of what it describes.</summary>
public sealed class DocumentationUnderAttributeTests
{
    /// <summary>
    /// Documentation placed between an attribute and its target declaration is recognized and anchored to that comment line.
    /// </summary>
    /// <param name="type">The artifact type to inspect (<c>class</c> or <c>method</c>).</param>
    /// <param name="commentLine">The expected 1-based line number of the documentation comment.</param>
    [Theory]
    [InlineData("class", 2)]
    [InlineData("method", 6)]
    public void SeesADocumentationCommentBetweenTheAttributeAndTheDeclaration(string type, int commentLine)
    {
        var source = """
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
        var artifact = FindSingle(artifacts, type);
        var documentationPresent = artifact.FindProperty("documentationPresent");

        Assert.NotNull(documentationPresent);
        Assert.True(documentationPresent.Value.Flag);

        var zone = Assert.IsType<SourceSpan>(artifact.Reach.Documentation);

        Assert.Equal(commentLine, zone.StartLine);
        Assert.Equal(commentLine, zone.EndLine);
    }

    private static Artifact FindSingle(IReadOnlyList<Artifact> artifacts, string type)
    {
        var matches = new List<Artifact>();

        foreach(var candidate in artifacts)
        {
            if(string.CompareOrdinal(candidate.Type, type) == 0)
                matches.Add(candidate);
        }

        return Assert.Single(matches);
    }
}