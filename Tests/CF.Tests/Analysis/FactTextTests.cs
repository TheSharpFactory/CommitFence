using System;
using System.Collections.Generic;
using CF.Analysis.Facts;
using CF.Analysis.Fixing;
using Microsoft.CodeAnalysis;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The key of a use holds its fields in one line that no field can break, and the uses of a file follow the order of the keys.
/// </summary>
public sealed class FactTextTests
{
    /// <summary>
    /// Fields with nothing to escape are kept as they are, empty ones and letters outside ASCII included.
    /// </summary>
    [Fact]
    public void PlainFieldsAreJoinedAsTheyAre()
    {
        Assert.Equal("U||Año.日本.\U0001D4B3|", FactText.Join("U", string.Empty, "Año.日本.\U0001D4B3", string.Empty));
    }

    /// <summary>
    /// The four letters that would break a key are written as a percent sign and two uppercase digits, also when the first
    /// fields hold none, and everything around them stays as it is.
    /// </summary>
    [Fact]
    public void TheLettersThatBreakAKeyAreEscaped()
    {
        Assert.Equal("ñ||a%25b%7C日|%0D%0A", FactText.Join("ñ", string.Empty, "a%b|日", "\r\n"));
    }

    /// <summary>
    /// The uses of a file come in the ordinal order of their keys: by the member that uses, then by what it uses. The escaped
    /// signatures of the operators % and | take their place by the escaped text, both before &amp;.
    /// </summary>
    [Fact]
    public void TheUsesOfAFileComeInTheOrderOfTheirKeys()
    {
        var text = "class A\n{\n    public static A operator |(A a, A b) { return Or.Make(); }\n    public static A operator &(A a, A b) { return And.Make(); }\n"
            + "    public static A operator %(A a, A b) { return Rest.Make(); }\n}\nclass Or { public static A Make() { return null; } }\n"
            + "class And { public static A Make() { return null; } }\nclass Rest { public static A Make() { return null; } }\n";
        var walk = FixWalker.Walk(text, SourceCodeKind.Regular, new FixInput { Text = text });
        var made = new List<string>();

        foreach(var artifact in walk.Walked.Artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, "usage") != 0)
                continue;

            var target = artifact.FindProperty("target").Value.Text;

            if(target.EndsWith(".Make", StringComparison.Ordinal))
                made.Add(target);
        }

        Assert.Equal(new List<string> { "Rest.Make", "Or.Make", "And.Make" }, made);
    }
}