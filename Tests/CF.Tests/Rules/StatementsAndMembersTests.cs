using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Review;
using CF.Languages.CSharp.Reader;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// Checks loop, if-statement elseBody, field and constructor artifacts and their version floor.
/// </summary>
public sealed class StatementsAndMembersTests
{
    /// <summary>
    /// Reads a <c>for</c> loop nested inside a <c>foreach</c> loop with <c>forDepth</c> zero and counter <c>i</c>.
    /// </summary>
    [Fact]
    public void ReadsForLoopInsideForeachWithForDepthZeroAndCounterI()
    {
        var source = """
            class Sample
            {
                void Run(int[] items)
                {
                    foreach(var item in items)
                    {
                        for(var i = 0; i < item; i++)
                        {
                            Step(i);
                        }
                    }
                }
            }
            """;
        var artifacts = Read(source);
        var loops = FilterByType(artifacts, "loop");

        Assert.Equal(2, loops.Count);
        var outer = loops[0];
        var inner = loops[1];

        Assert.Equal("foreach", Text(outer, "kind"));
        Assert.Equal("for", Text(inner, "kind"));
        Assert.Equal("i", Text(inner, "counter"));
        Assert.True(Flag(inner, "startsAtZero"));
        Assert.Equal(0, Number(inner, "forDepth"));
        Assert.True(Flag(inner, "braces"));
        Assert.Equal(4, Number(inner, "lines"));
    }

    /// <summary>
    /// Nested <c>for</c> loops increment <c>forDepth</c> and reset to zero inside lambdas and local functions.
    /// </summary>
    [Fact]
    public void ReadsNestedForLoopWithForDepthOneAndResetsInsideLambdasAndLocalFunctions()
    {
        var source = """
            class Sample
            {
                void Run()
                {
                    for(var i = 0; i < 3; i++)
                    {
                        for(var j = 0L; j < 2; j++)
                        {
                            Action a = () =>
                            {
                                for(var k = 0; k < 1; k++)
                                {
                                }
                            };
                            void Local()
                            {
                                for(var m = 0; m < 1; m++)
                                {
                                }
                            }
                        }
                    }
                }
            }
            """;
        var loops = FilterByType(Read(source), "loop");

        Assert.Equal(4, loops.Count);
        Assert.Equal(0, Number(loops[0], "forDepth"));
        Assert.Equal("i", Text(loops[0], "counter"));
        Assert.Equal(1, Number(loops[1], "forDepth"));
        Assert.Equal("j", Text(loops[1], "counter"));
        Assert.True(Flag(loops[1], "startsAtZero"));
        Assert.Equal(0, Number(loops[2], "forDepth"));
        Assert.Equal(0, Number(loops[3], "forDepth"));
    }

    /// <summary>
    /// Reads a <c>for</c> loop that does not start at zero with <c>startsAtZero</c> false.
    /// </summary>
    [Fact]
    public void ReadsForLoopNotStartingAtZero()
    {
        var source = """
            class Sample
            {
                void Run(int last)
                {
                    for(var line = last; line >= 0; line--)
                    {
                        Step(line);
                    }
                }
            }
            """;
        var loop = SingleByType(Read(source), "loop");

        Assert.Equal("line", Text(loop, "counter"));
        Assert.False(Flag(loop, "startsAtZero"));
        Assert.Equal(0, Number(loop, "forDepth"));
    }

    /// <summary>
    /// Both standard and tuple-deconstructing <c>foreach</c> statements without braces are read accurately.
    /// </summary>
    /// <param name="statement">The <c>foreach</c> statement snippet under test.</param>
    [Theory]
    [InlineData("foreach(var item in items) Step(item);")]
    [InlineData("foreach(var (a, b) in items) Step(a);")]
    public void ReadsBothForeachFormsWithoutBraces(string statement)
    {
        var source = $$"""
            class Sample
            {
                void Run(int[] items)
                {
                    {{statement}}
                }
            }
            """;
        var loop = SingleByType(Read(source), "loop");

        Assert.Equal("foreach", Text(loop, "kind"));
        Assert.False(Flag(loop, "braces"));
        Assert.Equal(string.Empty, Text(loop, "counter"));
        Assert.False(Flag(loop, "startsAtZero"));
    }

    /// <summary>
    /// Reads <c>while</c> and <c>do</c> loops with and without braces.
    /// </summary>
    /// <param name="statement">The loop statement snippet under test.</param>
    /// <param name="kind">The expected loop <c>kind</c> property value.</param>
    /// <param name="braces">Whether the loop body uses braces.</param>
    [Theory]
    [InlineData("while(ready) Step();", "while", false)]
    [InlineData("do Step(); while(ready);", "do", false)]
    [InlineData("while(ready)\n{\n    Step();\n}", "while", true)]
    [InlineData("do\n{\n    Step();\n}\nwhile(ready);", "do", true)]
    public void ReadsWhileAndDoLoops(string statement, string kind, bool braces)
    {
        var source = $$"""
            class Sample
            {
                void Run(bool ready)
                {
                    {{statement}}
                }
            }
            """;
        var loop = SingleByType(Read(source), "loop");

        Assert.Equal(kind, Text(loop, "kind"));
        Assert.Equal(braces, Flag(loop, "braces"));
        Assert.Equal(string.Empty, Text(loop, "counter"));
        Assert.False(Flag(loop, "startsAtZero"));
    }

    /// <summary>
    /// Reads all four <c>elseBody</c> classifications: <c>if</c>, <c>block</c>, <c>statement</c>, and <c>none</c>.
    /// </summary>
    [Fact]
    public void ReadsAllFourElseBodyValues()
    {
        var source = """
            class Sample
            {
                void Run(bool a, bool b, bool c)
                {
                    if(a)
                    {
                        Step(1);
                    }
                    else if(b)
                    {
                        Step(2);
                    }
                    else
                    {
                        Step(3);
                    }

                    if(c)
                    {
                        Step(4);
                    }
                    else
                        Step(5);
                }
            }
            """;
        var ifs = FilterByType(Read(source), "if-statement");

        Assert.Equal(3, ifs.Count);
        Assert.Equal("if", Text(ifs[0], "elseBody"));
        Assert.Equal("block", Text(ifs[1], "elseBody"));
        Assert.Equal("statement", Text(ifs[2], "elseBody"));

        var noElse = SingleByType(Read("class C { void M(bool a) { if(a) { } } }"), "if-statement");

        Assert.Equal("none", Text(noElse, "elseBody"));
    }

    /// <summary>
    /// Reads field variable counts, <c>const</c>, <c>static</c>, <c>readonly</c>, modifiers, and containing types.
    /// </summary>
    [Fact]
    public void ReadsFieldVariablesConstModifiersAndContainingType()
    {
        var source = """
            public class Sample
            {
                private int _first, _second;

                /// <summary>The limit.</summary>
                public const int MaxCount = 5;

                private static readonly string _name = "x";
            }
            """;
        var fields = FilterByType(Read(source), "field");

        Assert.Equal(3, fields.Count);

        Assert.Equal("_first", Text(fields[0], "name"));
        Assert.Equal("private", Text(fields[0], "writtenAccess"));
        Assert.Equal("private", Text(fields[0], "modifiers"));
        Assert.False(Flag(fields[0], "isConst"));
        Assert.False(Flag(fields[0], "isStatic"));
        Assert.False(Flag(fields[0], "isReadonly"));
        Assert.Equal(2, Number(fields[0], "variables"));
        Assert.Equal("class", Text(fields[0], "containingType"));
        Assert.Equal("public", Text(fields[0], "containingTypeWrittenAccess"));
        Assert.False(Flag(fields[0], "documentationPresent"));

        Assert.Equal("MaxCount", Text(fields[1], "name"));
        Assert.Equal("public", Text(fields[1], "writtenAccess"));
        Assert.True(Flag(fields[1], "isConst"));
        Assert.False(Flag(fields[1], "isStatic"));
        Assert.False(Flag(fields[1], "isReadonly"));
        Assert.Equal(1, Number(fields[1], "variables"));
        Assert.True(Flag(fields[1], "documentationPresent"));

        Assert.Equal("_name", Text(fields[2], "name"));
        Assert.True(Flag(fields[2], "isStatic"));
        Assert.True(Flag(fields[2], "isReadonly"));
        Assert.Equal("private static readonly", Text(fields[2], "modifiers"));
    }

    /// <summary>
    /// Reads constructor parameters, access, static flag, and excludes primary constructors.
    /// </summary>
    [Fact]
    public void ReadsConstructorParametersAccessAndExcludesPrimaryConstructors()
    {
        var source = """
            internal class Sample
            {
                static Sample()
                {
                }

                /// <summary>Builds a sample.</summary>
                public Sample(int a, int b, int c, int d, int e)
                {
                }
            }

            public class Primary(int x);
            """;
        var constructors = FilterByType(Read(source), "constructor");

        Assert.Equal(2, constructors.Count);

        Assert.Equal(0, Number(constructors[0], "parameterCount"));
        Assert.Equal("none", Text(constructors[0], "writtenAccess"));
        Assert.True(Flag(constructors[0], "isStatic"));
        Assert.Equal("class", Text(constructors[0], "containingType"));
        Assert.Equal("Sample", Text(constructors[0], "containingTypeName"));
        Assert.Equal("internal", Text(constructors[0], "containingTypeWrittenAccess"));
        Assert.False(Flag(constructors[0], "documentationPresent"));
        Assert.Equal(3, Number(constructors[0], "lines"));

        Assert.Equal(5, Number(constructors[1], "parameterCount"));
        Assert.Equal("public", Text(constructors[1], "writtenAccess"));
        Assert.False(Flag(constructors[1], "isStatic"));
        Assert.Equal("class", Text(constructors[1], "containingType"));
        Assert.Equal("Sample", Text(constructors[1], "containingTypeName"));
        Assert.Equal("internal", Text(constructors[1], "containingTypeWrittenAccess"));
        Assert.True(Flag(constructors[1], "documentationPresent"));
        Assert.Equal(3, Number(constructors[1], "lines"));
    }

    /// <summary>
    /// Adding rules for loops, else bodies, fields, or constructors raises <c>requires</c> to 1.0.0.8.
    /// </summary>
    /// <param name="type">The target artifact type.</param>
    /// <param name="condition">The requirement condition passed to <c>--require</c>.</param>
    [Theory]
    [InlineData("loop", "kind=for")]
    [InlineData("if-statement", "elseBody=block")]
    [InlineData("field", "variables<=1")]
    [InlineData("constructor", "parameterCount<=4")]
    public void RulesUsingNewTypesOrPropertiesAskForVersion1008(string type, string condition)
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var added = fixture.Commands.Run("rules", "add", "R", "--for", type, "--title", "Rule", "--require", condition);

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("1.0.0.8", fixture.Settings().Requires);
        }
    }

    /// <summary>
    /// Field and constructor reaches include the containing type header and documentation span.
    /// </summary>
    [Fact]
    public void FieldAndConstructorReachesIncludeContainingTypeHeaderAndDocumentation()
    {
        var source = """
            public class Sample
            {
                /// <summary>The field.</summary>
                private int _value;

                [Obsolete]
                /// <summary>The constructor.</summary>
                public Sample(int value)
                {
                    _value = value;
                }
            }
            """;
        var artifacts = Read(source);
        var field = SingleByType(artifacts, "field");
        var constructor = SingleByType(artifacts, "constructor");

        var fieldHeader = Assert.Single(field.Reach.DependsOn);

        Assert.Equal(1, fieldHeader.StartLine);
        Assert.Equal(3, Assert.IsType<SourceSpan>(field.Reach.Documentation).StartLine);

        var ctorHeader = Assert.Single(constructor.Reach.DependsOn);

        Assert.Equal(1, ctorHeader.StartLine);
        Assert.Equal(7, Assert.IsType<SourceSpan>(constructor.Reach.Documentation).StartLine);
        Assert.True(Flag(constructor, "documentationPresent"));
    }

    private static IReadOnlyList<Artifact> Read(string source)
    {
        return new CSharpCodeReader().Read(new CodeFile("src/Sample.cs", "csharp", source));
    }

    private static List<Artifact> FilterByType(IReadOnlyList<Artifact> artifacts, string type)
    {
        var matches = new List<Artifact>();

        foreach(var artifact in artifacts)
        {
            if(string.CompareOrdinal(artifact.Type, type) == 0)
                matches.Add(artifact);
        }

        return matches;
    }

    private static Artifact SingleByType(IReadOnlyList<Artifact> artifacts, string type)
    {
        return Assert.Single(FilterByType(artifacts, type));
    }

    private static string Text(Artifact artifact, string property)
    {
        var found = artifact.FindProperty(property);

        Assert.NotNull(found);
        return found.Value.Text;
    }

    private static bool Flag(Artifact artifact, string property)
    {
        var found = artifact.FindProperty(property);

        Assert.NotNull(found);
        return found.Value.Flag;
    }

    private static long Number(Artifact artifact, string property)
    {
        var found = artifact.FindProperty(property);

        Assert.NotNull(found);
        return found.Value.Number;
    }
}