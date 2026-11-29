using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Languages.CSharp.Reader;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>Checks the constructs found in C# syntax and what their findings point to.</summary>
public sealed class ConstructTests
{
    /// <summary>Finds every construct, including the nested patterns and the index inside the range.</summary>
    [Fact]
    public void ReadsEachKindAtItsOwnSpanInWalkerOrder()
    {
        var source = """
            #nullable enable
            class C(int seed)
            {
                [Obsolete] void Inline() { }
                [Fact]
                /// <summary>A method.</summary>
                void Read(object item, string text)
                {
                    var access = text?.Length;
                    var required = text ?? throw new Exception();
                    text ??= "default";
                    var choice = seed switch
                    {
                        _ => 1
                    };
                    var recursive = item is { Length: > 0 };
                    var inverted = item is not string;
                    var compound = seed is 1 and 2 or 3;
                    var list = item is [1, ..];
                    var constant = item is null;
                    var slice = text[1..^1];
                    Func<int, int> map = x => x + 1;
                    Func<int, int> oldMap = delegate (int x) { return x + 1; };
                    int Identity(int x) { return x; }
                    var query = from x in text select x;
                    List<int> target = new();
                    int[] collection = [1, 2];
                    using var stream = new MemoryStream();
                    (int, string) pair = (1, "one");
                    var (first, second) = pair;
                    int a = 1, b = 2;
                    var self = this.Value;
                    var forced = text!;
                }

                int Value { get; }
            }
            """;
        var expected = new string[]
        {
            "nullable-directive 1:1-1",
            "primary-constructor 2:8-2",
            "inline-attribute 4:5-4",
            "doc-below-attribute 5:5-5",
            "conditional-access 9:22-9",
            "coalesce 10:24-10",
            "throw-expression 10:32-10",
            "coalesce-assignment 11:9-11",
            "switch-expression 12:22-15",
            "recursive-pattern 16:33-16",
            "relational-pattern 16:43-16",
            "not-pattern 17:32-17",
            "or-pattern 18:32-18",
            "and-pattern 18:32-18",
            "list-pattern 19:28-19",
            "constant-pattern 20:32-20",
            "range 21:26-21",
            "index-from-end 21:29-21",
            "lambda 22:30-22",
            "anonymous-method 23:33-23",
            "local-function 24:9-24",
            "query-expression 25:21-25",
            "target-typed-new 26:28-26",
            "collection-expression 27:28-27",
            "using-declaration 28:9-28",
            "tuple-type 29:9-29",
            "tuple-literal 29:30-29",
            "deconstruction 30:13-30",
            "multiple-variables 31:9-31",
            "this-access 32:20-32",
            "null-forgiving 33:22-33"
        };

        var constructs = ReadConstructs(source);
        var actual = new List<string>();

        foreach(var construct in constructs)
        {
            var kind = Assert.IsType<Property>(construct.FindProperty("kind"));
            var lines = Assert.IsType<Property>(construct.FindProperty("lines"));
            var span = construct.Span;

            actual.Add(FormattableString.Invariant($"{kind.Value.Text} {span.StartLine}:{span.StartColumn}-{span.EndLine}"));

            Assert.Equal(span.EndLine - span.StartLine + 1, lines.Value.Number);
        }

        Assert.Equal(expected, actual);
        Assert.Equal(6, Assert.Single(constructs[3].Reach.DependsOn).StartLine);
    }

    /// <summary>Keeps related but allowed syntax out of the constructs.</summary>
    [Fact]
    public void IgnoresTypePatternsCaseLabelsOrdinaryParametersFieldsAndExplicitNew()
    {
        var source = """
            class C
            {
                int a, b;

                C(int x) { }

                void Read<[A] T>([B] Exception ex)
                {
                    if (ex is FileNotFoundException missing) { }
                    if (ex is IOException) { }
                    switch (a)
                    {
                        case 0: break;
                    }

                    var list = new List<int>();
                }
            }
            """;

        var constructs = ReadConstructs(source);

        Assert.Empty(constructs);
    }

    /// <summary>Finds nullable directives among other preprocessor directives.</summary>
    [Fact]
    public void ReadsNullableDirectivesWithConditionalDirectives()
    {
        var source = """
            #if DEBUG
            class DebugOnly { }
            #endif
            #nullable disable
            class C { }
            """;

        var construct = Assert.Single(ReadConstructs(source));

        var kind = Assert.IsType<Property>(construct.FindProperty("kind"));

        Assert.Equal("nullable-directive", kind.Value.Text);
        Assert.Equal(4, construct.Span.StartLine);
        Assert.Equal(4, construct.Span.EndLine);
    }

    /// <summary>Reads the construct artifacts in the order returned by the C# reader.</summary>
    private static List<Artifact> ReadConstructs(string source)
    {
        var artifacts = new CSharpCodeReader().Read(new CodeFile("src/C.cs", "csharp", source));
        var constructs = new List<Artifact>();

        foreach(var artifact in artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, "construct") == 0)
                constructs.Add(artifact);
        }

        return constructs;
    }
}