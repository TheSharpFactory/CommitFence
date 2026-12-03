using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Tests.Analysis.Support;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks that the library takes the rules and returns what breaks them: for a fragment of code and for a folder.
/// </summary>
public sealed class CodeAnalyzerRulesTests
{
    private static string[] TuplePlaces { get; } = { "CR17-3 7:23", "CR17-3 7:29" };

    private static string[] BrokenByTheSamples { get; } =
    {
        "CR25-1", "CR26-1", "CR26-2", "CR26-5", "CR04-1", "CR04-2", "CR16-2", "CR12-2", "CR03-1", "CR03-2",
        "CR15-1", "CR17-2", "CR17-3", "CR18-1", "CR27-1", "CR28-1", "TEAM012", "TEAM013"
    };

    private static string[] BothRulesPlaces { get; } = { "TEAM010 7:9", "TEAM011 15:5" };

    private static string[] UnusedConstPlaces { get; } = { "CR19-1 7:5" };

    private static string[] PartialClassPlaces { get; } = { "CR26-2 3:1", "CR26-2 3:1" };

    private static string TupleCall { get; } = """
        namespace Sample;

        public class Pair
        {
            public object Make()
            {
                return System.Tuple.Create(1, 2);
            }
        }
        """;

    private static string MissingSwitch { get; } = """
        namespace Sample;

        public class Router
        {
            public int Route()
            {
                switch(Missing.Kind.Value)
                {
                    case 1:
                        return 1;
                }

                return 0;
            }
        }
        """;

    private static string TextSwitch { get; } = """
        namespace Sample;

        public class Router
        {
            public int Route(string text)
            {
                switch(text)
                {
                    case "a":
                        return 1;
                }

                return 0;
            }
        }
        """;

    private static string ComparisonSwitch { get; } = """
        using System;

        namespace Sample;

        public class Router
        {
            public int Route(Comparison comparison)
            {
                switch(comparison)
                {
                    case Comparison.A:
                        return 1;
                }

                return 0;
            }
        }
        """;

    private static string ComparisonEnumType { get; } = """
        public enum Comparison
        {
            A,
            B
        }
        """;

    private static string ComparisonEnumFile { get; } = """
        namespace Sample;

        public enum Comparison
        {
            A,
            B
        }
        """;

    private static string MissingThisCall { get; } = """
        namespace Sample;

        public class Window
        {
            public void Run()
            {
                this.MissingExtension();
            }
        }
        """;

    private static string ThisField { get; } = """
        namespace Sample;

        public class Window
        {
            private int _count;

            public int Run()
            {
                return this._count;
            }
        }
        """;

    private static string BreaksBoth { get; } = """
        namespace Sample;

        internal class Calc
        {
            public int Sign(int x)
            {
                if(x > 0)
                {
                    return 1;
                }

                return 0;
            }

            protected int Hidden()
            {
                return 1;
            }
        }
        """;

    private static string KeepsBoth { get; } = """
        namespace Sample;

        internal class Calc
        {
            public int Sign(int x)
            {
                if(x > 0)
                    return 1;

                return 0;
            }

            private int Hidden()
            {
                return 1;
            }
        }
        """;

    private static string ConstNames { get; } = """
        namespace Sample;

        public class Names
        {
            public const int Used = 1;

            public const int Free = 2;

            public const int Base = 5;

            public const int Derived = Base + 1;
        }
        """;

    private static string ConstUser { get; } = """
        using System.ComponentModel;

        namespace Sample;

        public class Other
        {
            [DefaultValue(Names.Used)]
            public int First { get; set; }

            [DefaultValue(Names.Derived)]
            public int Second { get; set; }
        }
        """;

    /// <summary>
    /// The rule "no System.Tuple" finds the use at the call: at the type and at the method.
    /// </summary>
    [Fact]
    public void ARuleIsFoundInAFragmentAtTheTypeAndAtTheMethod()
    {
        var found = CodeAnalyzer.AnalyzeFragment(TupleCall, ProductRules.Only("CR17-3"));

        Assert.Equal(TuplePlaces, Places(found));

        foreach(var finding in found)
        {
            Assert.Null(finding.File);
            Assert.Equal("csharp", finding.Language);
        }
    }

    /// <summary>
    /// Code written to break the rules of each family of what the compiler says (the access of a method, of a class and of
    /// the type around a method, what a switch is on, what a comparison with null compares, the member reached through this,
    /// and what a name refers to) is found by every rule of the family, and every sample breaks something.
    /// </summary>
    [Fact]
    public void CodeThatBreaksEachFamilyOfRulesIsFound()
    {
        var rules = ProductRules.ForFragments();
        var samples = new string[] { ViolatingSamples.Access, ViolatingSamples.Constructs, ViolatingSamples.Uses, ViolatingSamples.Statements, ViolatingSamples.ScriptOnly };
        var broken = new HashSet<string>(StringComparer.Ordinal);

        for(var i = 0; i < samples.Length; i++)
        {
            var found = CodeAnalyzer.AnalyzeFragment(samples[i], rules);

            Assert.NotEmpty(found);

            foreach(var finding in found)
            {
                broken.Add(finding.RuleId);
            }
        }

        foreach(var id in BrokenByTheSamples)
        {
            Assert.True(broken.Contains(id), "no sample breaks " + id);
        }
    }

    /// <summary>
    /// The owner's two rules, no braces around a single-line if and methods that are public or private inside an internal
    /// class, are each found on code that breaks them and not on code that keeps them.
    /// </summary>
    [Fact]
    public void TheOwnersTwoRulesAreFoundWhereTheyAreBrokenAndNotWhereTheyAreKept()
    {
        var rules = RulesFixture.Parse("{ \"rules\": [ " + RulesFixture.BracedIfRule + ", " + RulesFixture.MethodRule + " ] }").Rules;

        Assert.Equal(BothRulesPlaces, Places(CodeAnalyzer.AnalyzeFragment(BreaksBoth, rules)));
        Assert.Empty(CodeAnalyzer.AnalyzeFragment(KeepsBoth, rules));
    }

    /// <summary>
    /// In a folder a rule broken in one of two files is found in that file only, under its full path.
    /// </summary>
    [Fact]
    public void ARuleBrokenInOneOfTwoFilesIsFoundInThatFile()
    {
        using(var folder = new TestFolder())
        {
            var broken = Write(folder, "Broken.cs", TupleCall);

            Write(folder, "Clean.cs", KeepsBoth);

            var found = CodeAnalyzer.AnalyzeFolder(folder.Path, ProductRules.Only("CR17-3")).Findings;

            Assert.Equal(2, found.Count);

            foreach(var finding in found)
            {
                Assert.Equal(broken, finding.File);
            }
        }
    }

    /// <summary>
    /// A const field that another file needs as a constant, directly or through the initializer of another const field, is
    /// not reported; one that nothing needs is. A fragment cannot tell, so it judges no rule that asks.
    /// </summary>
    [Fact]
    public void AConstFieldNeededByAnotherFileIsNotReported()
    {
        using(var folder = new TestFolder())
        {
            var names = Write(folder, "Names.cs", ConstNames);

            Write(folder, "Other.cs", ConstUser);

            var found = CodeAnalyzer.AnalyzeFolder(folder.Path, ProductRules.Only("CR19-1")).Findings;

            Assert.Equal(UnusedConstPlaces, Places(found));
            Assert.Equal(names, found[0].File);

            // one fragment cannot tell, and has no file name: those rules are not judged on it, and that is no error
            Assert.Empty(CodeAnalyzer.AnalyzeFragment(ConstNames, ProductRules.Only("CR19-1", "CR21-1", "CR22-2", "CR24-1")));
        }
    }

    /// <summary>
    /// A class written public partial in one file and only partial in the other has the same declared access in both, so a
    /// rule on the declared access finds both parts.
    /// </summary>
    [Fact]
    public void AClassWrittenPartialInOneFileHasTheAccessOfTheWholeClass()
    {
        using(var folder = new TestFolder())
        {
            var first = Write(folder, "First.cs", "namespace Sample;\n\npublic partial class Split\n{\n}\n");
            var second = Write(folder, "Second.cs", "namespace Sample;\n\npartial class Split\n{\n}\n");

            var found = CodeAnalyzer.AnalyzeFolder(folder.Path, ProductRules.Only("CR26-2")).Findings;

            Assert.Equal(PartialClassPlaces, Places(found));
            Assert.Equal(first, found[0].File);
            Assert.Equal(second, found[1].File);
        }
    }

    /// <summary>
    /// Code that cannot be parsed is never reported as clean: the folder's message names the file, and a fragment's error says where.
    /// </summary>
    [Fact]
    public void CodeThatCannotBeParsedThrows()
    {
        using(var folder = new TestFolder())
        {
            var bad = Write(folder, "Bad.cs", "namespace Sample;\n\npublic class Broken\n{\n    public void\n}\n");

            var inFolder = (CodeReadException)null;
            var inFragment = (CodeReadException)null;
            var withoutRules = (ArgumentNullException)null;

            try
            {
                CodeAnalyzer.AnalyzeFolder(folder.Path, ProductRules.Only("CR17-3"));
            }
            catch(CodeReadException exception)
            {
                inFolder = exception;
            }

            try
            {
                CodeAnalyzer.AnalyzeFragment("public class Broken {", ProductRules.Only("CR17-3"));
            }
            catch(CodeReadException exception)
            {
                inFragment = exception;
            }

            try
            {
                CodeAnalyzer.AnalyzeFragment("class A { }", null);
            }
            catch(ArgumentNullException exception)
            {
                withoutRules = exception;
            }

            Assert.NotNull(inFolder);
            Assert.Contains(bad, inFolder.Message, StringComparison.Ordinal);
            Assert.NotNull(inFragment);
            Assert.True(inFragment.Line.HasValue);
            Assert.NotNull(withoutRules);
        }
    }

    /// <summary>
    /// A switch over a type that does not resolve, such as a package's enum, gives no answer, so the rule about what a switch
    /// is on is not judged there; the same rule still finds a switch over a type that resolves and breaks it.
    /// </summary>
    [Fact]
    public void ASwitchOverATypeThatDoesNotResolveIsNotReported()
    {
        var rules = ProductRules.Only("CR16-2");

        Assert.Empty(CodeAnalyzer.AnalyzeFragment(MissingSwitch, rules));
        Assert.Equal("CR16-2 7:9", Assert.Single(Places(CodeAnalyzer.AnalyzeFragment(TextSwitch, rules))));
    }

    /// <summary>
    /// A switch over a name that the compiler binds with an error, such as an enum of another file whose name is also that of a
    /// generic delegate of the framework, gives no answer; with the enum declared, or with a string, the rule judges as before.
    /// </summary>
    [Fact]
    public void ASwitchOverANameBoundWithAnErrorIsNotReported()
    {
        var rules = ProductRules.Only("CR16-2");
        var text = ComparisonSwitch.Replace("Comparison comparison", "string comparison").Replace("Comparison.A", "\"a\"");

        Assert.Empty(CodeAnalyzer.AnalyzeFragment(ComparisonSwitch, rules));
        Assert.Empty(CodeAnalyzer.AnalyzeFragment(ComparisonSwitch + "\n" + ComparisonEnumType, rules));
        Assert.Equal("CR16-2 9:9", Assert.Single(Places(CodeAnalyzer.AnalyzeFragment(text, rules))));
    }

    /// <summary>
    /// A switch in one file over an enum that another file of the folder declares is judged with the enum: no finding.
    /// </summary>
    [Fact]
    public void ASwitchOverAnEnumOfAnotherFileIsNotReported()
    {
        using(var folder = new TestFolder())
        {
            Write(folder, "Comparison.cs", ComparisonEnumFile);
            Write(folder, "Router.cs", ComparisonSwitch);

            Assert.Empty(CodeAnalyzer.AnalyzeFolder(folder.Path, ProductRules.Only("CR16-2")).Findings);
        }
    }

    /// <summary>
    /// A member reached through this that does not resolve, such as a package's extension method, gives no answer, so the
    /// rule about this. is not judged there; the same rule still finds a member that resolves and breaks it.
    /// </summary>
    [Fact]
    public void AMemberReachedThroughThisThatDoesNotResolveIsNotReported()
    {
        var rules = ProductRules.Only("CR03-1");

        Assert.Empty(CodeAnalyzer.AnalyzeFragment(MissingThisCall, rules));
        Assert.Equal("CR03-1 9:16", Assert.Single(Places(CodeAnalyzer.AnalyzeFragment(ThisField, rules))));
    }

    private static string Write(TestFolder folder, string name, string text)
    {
        var path = Path.Combine(folder.Path, name);

        File.WriteAllText(path, text);

        return path;
    }

    private static List<string> Places(IReadOnlyList<Finding> findings)
    {
        var places = new List<string>();

        foreach(var finding in findings)
        {
            places.Add(finding.RuleId + " " + finding.Line.Value + ":" + finding.Column.Value);
        }

        places.Sort(StringComparer.Ordinal);

        return places;
    }
}