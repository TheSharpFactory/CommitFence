using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Collections;
using CF.Core.Structure;
using CF.Core.Texts;
using CF.Languages.CSharp.Meaning;
using CF.Tests.Meaning.Support;
using Xunit;

namespace CF.Tests.Meaning;

/// <summary>
/// The layer directions: what counts as a dependency, and which uses the judge cannot place in a module.
/// </summary>
public sealed class MeaningLayerTests
{
    private static readonly string[] _consumerModule = new string[] { "project:Shop.Consumer" };
    private static readonly string[] _forbiddenFolder = new string[] { "folder:src/Shop.Shared/Forbidden/**" };
    private static readonly string[] _allowedFolder = new string[] { "folder:src/Shop.Shared/Allowed/**" };
    private static readonly string[] _forbiddenNamespace = new string[] { "namespace:Shop.Shared.Forbidden" };
    private static readonly string[] _allowedNamespace = new string[] { "namespace:Shop.Shared.Allowed" };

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

    private static List<int?> LinesOf(IEnumerable<StructureViolation> violations)
    {
        var lines = new List<int?>();

        foreach(var violation in violations)
        {
            lines.Add(violation.Place.Line);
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

        var judge = new MeaningHarness().Judge(settings);
        var answers = MeaningCompiler.Answers(analysis);
        var violations = judge.Judge(answers);

        // one violation for each member that depends on the forbidden layer without ever writing its name, and none for the allowed one
        foreach(var violation in violations)
        {
            Assert.Equal("Reports/Forms.cs", violation.Use.File);
        }

        Assert.Equal(MarkedLines(Forms, "// L"), LinesOf(violations));
        Assert.Empty(judge.FindUnplaced(answers));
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
        var unplacedJudge = new MeaningHarness().Judge(byFolder);
        var unplacedAnswers = Answers(Use(string.Empty));

        Assert.Empty(unplacedJudge.Judge(unplacedAnswers));
        var unplaced = Assert.Single(unplacedJudge.FindUnplaced(unplacedAnswers));

        Assert.Equal("src/Shop.Consumer/Consumer.cs", unplaced.File);
        Assert.Equal("Shop.Consumer.Consumer.Go", unplaced.Member);
        Assert.Equal("Shop.Shared.Forbidden.Secret", unplaced.UsedType);
        Assert.Equal("Shop.Shared", unplaced.UsedAssembly);

        // the namespace alone places the same use, and it is a breach
        var byNameJudge = new MeaningHarness().Judge(byNamespace);
        var byName = byNameJudge.Judge(Answers(Use(string.Empty)));

        Assert.Equal("src/Shop.Consumer/Consumer.cs", Assert.Single(byName).Use.File);
        Assert.Empty(byNameJudge.FindUnplaced(Answers(Use(string.Empty))));

        // with the file of the type known, the folder places it too
        var placedJudge = new MeaningHarness().Judge(byFolder);
        var placedAnswers = Answers(Use("src/Shop.Shared/Forbidden/Secret.cs"));

        Assert.Equal(9, Assert.Single(placedJudge.Judge(placedAnswers)).Place.Line);
        Assert.Empty(placedJudge.FindUnplaced(placedAnswers));
    }

    private static int CompareLines(int? left, int? right)
    {
        return Nullable.Compare(left, right);
    }
}