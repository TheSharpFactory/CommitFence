using CF.Core.Code;
using CF.Languages.CSharp.Reader;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// Members of a C# 14 extension block belong to the static class around the block: their containing type, its access,
/// and the class header in their reach come from that class.
/// </summary>
public sealed class ExtensionBlockMemberTests
{
    private static string Source { get; } = """
        namespace Sample;

        public static class StringExtensions
        {
            extension(string value)
            {
                public int Twice()
                {
                    return value.Length * 2;
                }

                public int Size
                {
                    get
                    {
                        return value.Length;
                    }
                }
            }
        }
        """;

    /// <summary>
    /// A method inside an extension block reports the enclosing static class as its containing type and access.
    /// </summary>
    [Fact]
    public void AMethodInAnExtensionBlockBelongsToTheClassAroundTheBlock()
    {
        var method = Single("method");

        Assert.Equal("class", Text(method, "containingType"));
        Assert.Equal("StringExtensions", Text(method, "containingTypeName"));
        Assert.Equal("public", Text(method, "containingTypeWrittenAccess"));
    }

    /// <summary>
    /// A property inside an extension block reports the enclosing static class as its containing type and access.
    /// </summary>
    [Fact]
    public void APropertyInAnExtensionBlockBelongsToTheClassAroundTheBlock()
    {
        var property = Single("property");

        Assert.Equal("class", Text(property, "containingType"));
        Assert.Equal("public", Text(property, "containingTypeWrittenAccess"));
    }

    /// <summary>
    /// The enclosing class header line is included in the reach dependencies of an extension block member.
    /// </summary>
    [Fact]
    public void TheClassHeaderIsInTheReachOfAMemberOfAnExtensionBlock()
    {
        var method = Single("method");
        var header = false;

        foreach(var span in method.Reach.DependsOn)
        {
            if(span.StartLine <= 3 && span.EndLine >= 3)
                header = true;
        }

        Assert.True(header);
    }

    /// <summary>
    /// An extension block construct is not classified as a primary constructor.
    /// </summary>
    [Fact]
    public void AnExtensionBlockIsNotAPrimaryConstructor()
    {
        var artifacts = new CSharpCodeReader().Read(new CodeFile("src/StringExtensions.cs", "csharp", Source));

        foreach(var artifact in artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, "construct") == 0)
                Assert.NotEqual("primary-constructor", Text(artifact, "kind"));
        }
    }

    private static Artifact Single(string type)
    {
        var artifacts = new CSharpCodeReader().Read(new CodeFile("src/StringExtensions.cs", "csharp", Source));
        var found = (Artifact)null;

        foreach(var artifact in artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, type) != 0)
                continue;

            Assert.Null(found);
            found = artifact;
        }

        Assert.NotNull(found);
        return found;
    }

    private static string Text(Artifact artifact, string property)
    {
        var found = artifact.FindProperty(property);

        Assert.NotNull(found);
        return found.Value.Text;
    }
}