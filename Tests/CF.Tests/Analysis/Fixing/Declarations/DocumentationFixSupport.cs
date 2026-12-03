using CF.Core.Code;
using CF.Core.Rules;
using CF.Languages.CSharp.Reader;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// Builds the rules about documentation that the tests of the documentation writers use, and reads a fixed text again the way
/// the review reads it. Every rule is made up for the test.
/// </summary>
internal static class DocumentationFixSupport
{
    /// <summary>The three lines the model writes for an empty summary.</summary>
    public static string[] EmptySummary { get; } = new string[] { "/// <summary>", "/// <para></para>", "/// </summary>" };

    /// <summary>A rule that requires every declaration of the type to have a documentation comment.</summary>
    public static RuleDefinition Present(string artifactType)
    {
        var require = Conditions(Condition("documentationPresent", Comparison.Is, Flag(true)));

        return Requiring("T-DOC", artifactType, NoConditions, require);
    }

    /// <summary>A rule that requires every declaration of the type to have a complete documentation comment.</summary>
    public static RuleDefinition Complete(string artifactType)
    {
        var require = Conditions(Condition("documentationComplete", Comparison.Is, Flag(true)));

        return Requiring("T-DOC", artifactType, NoConditions, require);
    }

    /// <summary>Reads the text again and asserts that every declaration of the type has documentation, complete when asked.</summary>
    /// <param name="text">The fixed text.</param>
    /// <param name="artifactType">The artifact type the rule was about.</param>
    /// <param name="complete">Whether the comment must be complete too.</param>
    public static void AssertDocumented(string text, string artifactType, bool complete)
    {
        var artifacts = new CSharpCodeReader().Read(new CodeFile("src/C.cs", "csharp", text));
        var seen = 0;

        foreach(var artifact in artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, artifactType) != 0)
                continue;

            seen++;

            Assert.True(artifact.FindProperty("documentationPresent").Value.Flag);

            if(complete)
                Assert.True(artifact.FindProperty("documentationComplete").Value.Flag);
        }

        Assert.True(seen > 0);
    }
}