using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Texts;
using CF.Languages.CSharp.Meaning;
using CF.Tests.Meaning.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>
/// The layer directions: what counts as a dependency, which of them are new in a push, and what the review says when it
/// cannot place one.
/// </summary>
public sealed class MeaningLayerTests
{
    private static readonly string[] _consumerModule = new string[] { "project:Shop.Consumer" };
    private static readonly string[] _forbiddenFolder = new string[] { "folder:src/Shop.Shared/Forbidden/**" };
    private static readonly string[] _allowedFolder = new string[] { "folder:src/Shop.Shared/Allowed/**" };
    private static readonly string[] _forbiddenNamespace = new string[] { "namespace:Shop.Shared.Forbidden" };
    private static readonly string[] _allowedNamespace = new string[] { "namespace:Shop.Shared.Allowed" };

    private static string Secret { get; } = """
        using System;

        namespace Shop.Infrastructure;

        public class Secret
        {
            public int Fn()
            {
                return 3;
            }
        }

        """;

    private static string Factory { get; } = """
        using System;
        using Shop.Infrastructure;

        namespace Shop.Factory;

        public static class Source
        {
            public static Secret Make()
            {
                return new Secret();
            }
        }

        """;

    private static string ServiceBefore { get; } = """
        using System;
        using Shop.Factory;
        using Shop.Infrastructure;

        namespace Shop.Reports;

        public class Service
        {
            private static readonly object _a = new Secret(),
                _b = 1;

            public static event Func<int>? E1 = Source.Make().Fn,
                E2 = null;

            public static object P1 { get; } = new Secret();

            public int Count { get; } = 1;
        }

        """;

    private static string ServiceAfter { get; } = """
        using System;
        using Shop.Factory;
        using Shop.Infrastructure;

        namespace Shop.Reports;

        // a comment that moves every line below it
        // and another
        public class Service
        {
            private static readonly object _a = new Secret(),
                _b = new Secret(); // new

            public static event Func<int>? E1 = Source.Make().Fn,
                E2 = Source.Make().Fn; // new

            public static object P1 { get; } = new Secret();

            public int Count { get; } = 2;

            public object Added()
            {
                return new Secret(); // new
            }
        }

        """;

    private static string Forms { get; } = """
        using System;
        using Shop.Domain;
        using Shop.Factory;
        using Shop.Infrastructure;

        namespace Shop.Reports;

        public class Forms
        {
            public void ImplicitFrom()
            {
                Source.Accept(5); // L
            }

            public int Extension()
            {
                return 3.Twice(); // L
            }

            public void GenericInferred()
            {
                Source.Wrap(Source.Make); // L
            }

            public void TargetNew()
            {
                Source.Accept(new()); // L
            }

            public void Allowed()
            {
                Source.Take(new()); // control
            }
        }

        """;

    private static Dictionary<string, string[]> CreateNamespaceModules()
    {
        return new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["infrastructure"] = new string[] { "namespace:Shop.Infrastructure" },
            ["factory"] = new string[] { "namespace:Shop.Factory" },
            ["reports"] = new string[] { "namespace:Shop.Reports" }
        };
    }

    private static MeaningUse Use(string usedFile)
    {
        return new MeaningUse
        {
            File = "src/Shop.Consumer/Consumer.cs",
            Member = "Shop.Consumer.Consumer.Go",
            MemberNamespace = "Shop.Consumer",
            MemberAssembly = "Shop.Consumer",
            Used = "Shop.Shared.Forbidden.Secret.Value",
            UsedType = "Shop.Shared.Forbidden.Secret",
            UsedNamespace = "Shop.Shared.Forbidden",
            UsedAssembly = "Shop.Shared",
            UsedFile = usedFile,
            Places = new List<SourcePoint> { new SourcePoint(9, 20) }
        };
    }

    private static MeaningAnswers Answers(MeaningUse use)
    {
        return new MeaningAnswers
        {
            Language = "csharp",
            Declarations = new List<MeaningDeclaration>(),
            Uses = new List<MeaningUse> { use },
            Parts = new List<string> { "src/Shop.Consumer/Shop.Consumer.csproj|net11.0" },
            Gaps = new List<string>(),
            FailedBuilds = new List<string>(),
            TreeAssemblies = new List<string> { "Shop.Consumer", "Shop.Shared" }
        };
    }

    private static List<int?> LinesOf(IEnumerable<Finding> findings)
    {
        var lines = new List<int?>();

        foreach(var finding in findings)
        {
            lines.Add(finding.Line);
        }

        StableSort.Sort(lines, CompareLines);

        return lines;
    }

    private static List<int?> MarkedLines(string text, string marker)
    {
        var lines = TextPieces.PiecesOf(text, '\n');
        var marked = new List<int?>();

        for(var i = 0; i < lines.Count; i++)
        {
            if(lines[i].EndsWith(marker, StringComparison.Ordinal))
                marked.Add(i + 1);
        }

        return marked;
    }

    /// <summary>Baseline comparison reports only new member dependencies.</summary>
    [Fact]
    public void OnlyNewMemberDependenciesSurviveBaselineComparison()
    {
        var folder = Path.Combine(TestPaths.Temp, "cf-meaning-baseline");
        var before = MeaningCompiler.Analyze("Shop", folder, new Dictionary<string, string>(StringComparer.Ordinal) { ["Infrastructure/Secret.cs"] = Secret, ["Factory/Source.cs"] = Factory, ["Reports/Service.cs"] = ServiceBefore });
        var after = MeaningCompiler.Analyze("Shop", folder, new Dictionary<string, string>(StringComparer.Ordinal) { ["Infrastructure/Secret.cs"] = Secret, ["Factory/Source.cs"] = Factory, ["Reports/Service.cs"] = ServiceAfter });
        var harness = new MeaningHarness();

        harness.Before.Before = MeaningCompiler.Answers(before);
        var settings = MeaningSettings.Layers(CreateNamespaceModules(), "factory -> infrastructure", "reports -> factory");

        var result = harness.Layers(settings, MeaningCompiler.Answers(after));

        // the second field, the second event and the new method; the old uses, the property and the edited initializer are not new
        foreach(var finding in result.Findings)
        {
            Assert.Equal("Reports/Service.cs", finding.File);
        }

        Assert.Equal(MarkedLines(ServiceAfter, "// new"), LinesOf(result.Findings));
        Assert.Equal(ExitCode.Blocked, result.ExitCode);
    }

    /// <summary>A layer rule finds dependencies even when the source never writes the type name.</summary>
    [Fact]
    public void LayerRuleFindsDependenciesWithoutATypeName()
    {
        var sources = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Infrastructure/Rich.cs"] = """
                namespace Shop.Infrastructure;

                public class Rich
                {
                    public static implicit operator Rich(int value)
                    {
                        return new Rich();
                    }
                }

                public static class Extensions
                {
                    public static int Twice(this int value)
                    {
                        return value * 2;
                    }
                }
                """,
            ["Domain/Money.cs"] = "namespace Shop.Domain;\n\npublic class Money\n{\n}\n",
            ["Factory/Source.cs"] = """
                using System;
                using System.Collections.Generic;
                using Shop.Domain;
                using Shop.Infrastructure;

                namespace Shop.Factory;

                public static class Source
                {
                    public static Rich Make()
                    {
                        return new Rich();
                    }

                    public static void Accept(Rich value)
                    {
                    }

                    public static void Take(Money value)
                    {
                    }

                    public static List<T> Wrap<T>(Func<T> maker)
                    {
                        return new List<T> { maker() };
                    }
                }
                """,
            ["Reports/Forms.cs"] = Forms
        };
        var analysis = MeaningCompiler.Analyze("Shop", Path.Combine(TestPaths.Temp, "cf-meaning-forms"), sources);
        var modules = CreateNamespaceModules();

        modules["domain"] = new string[] { "namespace:Shop.Domain" };
        var settings = MeaningSettings.Layers(modules, "infrastructure -> domain", "factory -> infrastructure", "factory -> domain", "reports -> domain", "reports -> factory");

        var result = new MeaningHarness().Layers(settings, MeaningCompiler.Answers(analysis), true);

        // one finding for each member that depends on the forbidden layer without ever writing its name, and none for the allowed one
        foreach(var finding in result.Findings)
        {
            Assert.Equal("ARCH001", finding.RuleId);
            Assert.Equal("Reports/Forms.cs", finding.File);
        }

        Assert.Equal(MarkedLines(Forms, "// L"), LinesOf(result.Findings));
        Assert.Empty(result.Skipped);
    }

    /// <summary>Both referencing assemblies resolve the same linked declaration.</summary>
    [Fact]
    public void LinkedDeclarationsResolveInBothReferencingAssemblies()
    {
        var first = Units("Shop.A", "Shop.CA", "src/Shop.CA/Consumer.cs");
        var second = Units("Shop.B", "Shop.CB", "src/Shop.CB/Consumer.cs");

        var answers = MeaningAnswerBuilder.Build(new UnitFacts[] { first, second }, new List<string>(), new List<string>(), new List<string> { "Shop.A", "Shop.B", "Shop.CA", "Shop.CB" });

        // the same file is compiled into two assemblies: a use of the type in either of them is placed in that file
        Assert.Equal(2, answers.Declarations.Count);
        Assert.Equal(2, answers.Uses.Count);

        foreach(var use in answers.Uses)
        {
            Assert.Equal("src/Shared/Linked.cs", use.UsedFile);
        }
    }

    private static UnitFacts Units(string assembly, string consumerAssembly, string consumerFile)
    {
        var declaration = new MeaningDeclaration
        {
            File = "src/Shared/Linked.cs",
            Start = new SourcePoint(3, 1),
            Kind = "class",
            Name = "Shared.Linked",
            Assembly = assembly,
            Access = "public",
            ContainerAccess = "public"
        };
        var use = new MeaningUse
        {
            File = consumerFile,
            Member = "Consumer.Run",
            MemberNamespace = "Shop.Consumer",
            MemberAssembly = consumerAssembly,
            Used = "Shared.Linked.Value",
            UsedType = "Shared.Linked",
            UsedNamespace = "Shared",
            UsedAssembly = assembly,
            UsedFile = string.Empty,
            Places = new List<SourcePoint> { new SourcePoint(7, 16) }
        };

        return new UnitFacts
        {
            PartKey = consumerAssembly + "|net11.0",
            FactLines = new List<string>(),
            ClosingLine = string.Empty,
            Declarations = new List<MeaningDeclaration> { declaration },
            Uses = new List<MeaningUse> { use }
        };
    }

    /// <summary>The layer review judges dependencies only when it can place them in a module.</summary>
    [Fact]
    public void LayerReviewOnlyJudgesDependenciesItCanPlace()
    {
        var byFolder = MeaningSettings.Layers(
            new Dictionary<string, string[]>(StringComparer.Ordinal) { ["consumer"] = _consumerModule, ["forbidden"] = _forbiddenFolder, ["allowed"] = _allowedFolder },
            "consumer -> allowed");
        var byNamespace = MeaningSettings.Layers(
            new Dictionary<string, string[]>(StringComparer.Ordinal) { ["consumer"] = _consumerModule, ["forbidden"] = _forbiddenNamespace, ["allowed"] = _allowedNamespace },
            "consumer -> allowed");

        // the file of the type is unknown (its project was not compiled): the folder cannot say where the type is
        var unplaced = new MeaningHarness().Layers(byFolder, Answers(Use(string.Empty)), true);

        Assert.Equal(ExitCode.Incomplete, unplaced.ExitCode);
        Assert.Empty(unplaced.Findings);
        var reason = Assert.Single(unplaced.Skipped);

        Assert.Contains("ARCH001", reason, StringComparison.Ordinal);
        Assert.Contains("src/Shop.Consumer/Consumer.cs", reason, StringComparison.Ordinal);
        Assert.Contains("Shop.Consumer.Consumer.Go", reason, StringComparison.Ordinal);
        Assert.Contains("Shop.Shared.Forbidden.Secret", reason, StringComparison.Ordinal);
        Assert.Contains("Shop.Shared", reason, StringComparison.Ordinal);

        // the namespace alone places the same use, and it is a breach
        var byName = new MeaningHarness().Layers(byNamespace, Answers(Use(string.Empty)), true);

        Assert.Equal(ExitCode.Blocked, byName.ExitCode);
        Assert.Equal("src/Shop.Consumer/Consumer.cs", Assert.Single(byName.Findings).File);
        Assert.Empty(byName.Skipped);

        // with the file of the type known, the folder places it too
        var placed = new MeaningHarness().Layers(byFolder, Answers(Use("src/Shop.Shared/Forbidden/Secret.cs")), true);

        Assert.Equal(ExitCode.Blocked, placed.ExitCode);
        Assert.Equal(9, Assert.Single(placed.Findings).Line);
        Assert.Empty(placed.Skipped);
    }

    /// <summary>A first push treats every violation as new.</summary>
    [Fact]
    public void FirstPushTreatsEveryViolationAsNew()
    {
        var settings = MeaningSettings.Layers(
            new Dictionary<string, string[]>(StringComparer.Ordinal) { ["consumer"] = _consumerModule, ["forbidden"] = _forbiddenNamespace },
            "forbidden -> consumer");
        var harness = new MeaningHarness();

        var first = harness.Layers(settings, Answers(Use("src/Shop.Shared/Forbidden/Secret.cs")), true);

        Assert.Equal(ExitCode.Blocked, first.ExitCode);
        Assert.Equal(9, Assert.Single(first.Findings).Line);

        foreach(var entry in first.Coverage)
        {
            Assert.Equal(CoverageStatus.Reviewed, entry.Status);
        }

        Assert.Empty(first.Skipped);
        Assert.Empty(harness.Before.Requests);
        Assert.Empty(harness.Snapshots.Moves);

        // the same use in a push whose tree before has it already is old, and that tree is built
        var later = new MeaningHarness();

        later.Before.Before = Answers(Use("src/Shop.Shared/Forbidden/Secret.cs"));
        var second = later.Layers(settings, Answers(Use("src/Shop.Shared/Forbidden/Secret.cs")));

        Assert.Empty(second.Findings);
        Assert.Single(later.Before.Requests);
    }

    private static int CompareLines(int? left, int? right)
    {
        return Nullable.Compare(left, right);
    }
}