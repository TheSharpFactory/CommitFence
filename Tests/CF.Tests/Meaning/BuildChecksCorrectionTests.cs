using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CF.Core.Code;
using CF.Tests.Meaning.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>Corrections to the checks from the build: generic consts, passed parameters and the size of a file.</summary>
public sealed class BuildChecksCorrectionTests
{
    private static string File { get; } = "Examples.cs";
    private static string GenericConsts { get; } = """
        namespace Examples;

        internal sealed class Generic<T>
        {
            public const int Direct = 1;
            public const int Base = 2;
            public const int Chained = Base + 1;
            public const int Unused = 9;
            public const int Inherited = 4;
        }

        internal sealed class Derived
        {
            public const int Last = Generic<int>.Inherited + 1;
        }

        internal sealed class User
        {
            public bool Run(int value)
            {
                switch(value)
                {
                    case Derived.Last:
                        return true;
                }

                return value is Generic<int>.Direct || value is Generic<string>.Chained;
            }
        }
        """;
    private static string Calls { get; } = """
        using System;

        namespace Examples;

        internal static class Helpers
        {
            public static int Count(this string text, int limit = 0)
            {
                return limit;
            }
        }

        internal sealed class Example
        {
            private static void Mix(int n, string s, params bool[] flags)
            {
            }

            private static void Pair(int n, int d)
            {
            }

            public void Run(string text)
            {
                Mix(s: "x", n: 1);
                Mix(1, "x", true, false);
                Mix(1, "x", Array.Empty<bool>());
                Mix(1, "x");
                text.Count();
                text.Count(2);
                Helpers.Count(text);
                Pair(1, default);
            }
        }
        """;

    [Fact]
    public void AConstOfAGenericTypeIsFoundThroughAConstructedTypeAndThroughAChain()
    {
        var artifacts = BuildChecksFixture.Read(File, GenericConsts);

        var needed = new Dictionary<string, bool>(StringComparer.Ordinal)
        {
            ["Direct"] = true,
            ["Base"] = true,
            ["Chained"] = true,
            ["Unused"] = false,
            ["Inherited"] = true,
            ["Last"] = true
        };
        var fields = BuildChecksFixture.OfType(artifacts, "field");

        Assert.Equal(needed.Count, fields.Count);
        foreach(var field in fields)
        {
            Assert.Equal(needed[BuildChecksFixture.Text(field, "name")], BuildChecksFixture.Flag(field, "neededAsConstant"));
        }
    }

    [Fact]
    public void PassedParametersAreListedByParameterWhateverTheOrderTheArgumentsWereWritten()
    {
        var artifacts = BuildChecksFixture.Read(File, Calls);

        Assert.Equal("System.Int32, System.String", Passed(artifacts, "Mix(s:", "Mix"));
    }

    [Fact]
    public void AParamsParameterCountsWhenAnArrayOrValuesWereWrittenForIt()
    {
        var artifacts = BuildChecksFixture.Read(File, Calls);

        Assert.Equal("System.Int32, System.String, System.Boolean[]", Passed(artifacts, "Mix(1, \"x\", true", "Mix"));
        Assert.Equal("System.Int32, System.String, System.Boolean[]", Passed(artifacts, "Array.Empty<bool>()", "Mix"));
        Assert.Equal("System.Int32, System.String", Passed(artifacts, "Mix(1, \"x\");", "Mix"));
    }

    [Fact]
    public void TheReceiverOfAnExtensionMethodIsNotAPassedArgumentButAStaticCallsFirstArgumentIs()
    {
        var artifacts = BuildChecksFixture.Read(File, Calls);

        Assert.Equal(string.Empty, Passed(artifacts, "text.Count();", "Count"));
        Assert.Equal("System.Int32", Passed(artifacts, "text.Count(2)", "Count"));
        Assert.Equal("System.String", Passed(artifacts, "Helpers.Count(text)", "Count"));
    }

    [Fact]
    public void ADefaultLiteralForAValueTypeParameterCounts()
    {
        var artifacts = BuildChecksFixture.Read(File, Calls);

        Assert.Equal("System.Int32, System.Int32", Passed(artifacts, "Pair(1, default)", "Pair"));
    }

    [Fact]
    public void AFileWithThousandsOfConstructsIsEnrichedAndEveryOneIsAnswered()
    {
        const int methods = 4000;
        var builder = new StringBuilder();

        builder.AppendLine("namespace Examples;");
        builder.AppendLine("internal sealed class Big");
        builder.AppendLine("{");
        builder.AppendLine("    public int P { get; set; }");
        for(var i = 0; i < methods; i++)
        {
            builder.AppendLine("    public int M" + i + "(int value)");
            builder.AppendLine("    {");
            builder.AppendLine("        switch(value)");
            builder.AppendLine("        {");
            builder.AppendLine("            default:");
            builder.AppendLine("                return this.P;");
            builder.AppendLine("        }");
            builder.AppendLine("    }");
        }

        builder.AppendLine("}");

        var artifacts = BuildChecksFixture.Read(File, builder.ToString());

        var accesses = BuildChecksFixture.Constructs(artifacts, "this-access");

        Assert.Equal(methods, accesses.Count);
        Assert.All(accesses, access => Assert.Equal("property", BuildChecksFixture.Text(access, "memberKind")));
        Assert.Equal(methods, BuildChecksFixture.OfType(artifacts, "switch-statement").Count);
    }

    private static string Passed(IReadOnlyList<Artifact> artifacts, string lineMarker, string targetPart)
    {
        var line = LineOf(Calls, lineMarker);
        var found = BuildChecksFixture.OfType(artifacts, "usage").Where(usage => usage.Span.StartLine == line && BuildChecksFixture.Flag(usage, "isCall") && BuildChecksFixture.Text(usage, "target").Contains(targetPart, StringComparison.Ordinal)).ToList();

        return BuildChecksFixture.Text(Assert.Single(found), "passedParameterTypes");
    }

    private static int LineOf(string source, string marker)
    {
        var lines = source.Split('\n');

        for(var i = 0; i < lines.Length; i++)
        {
            if(lines[i].Contains(marker, StringComparison.Ordinal))
                return i + 1;
        }

        throw new InvalidOperationException("No line holds " + marker);
    }
}