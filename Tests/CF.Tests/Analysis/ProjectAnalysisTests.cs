using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using CF.Core.Texts;
using CF.Tests.Analysis.Support;
using CF.Tests.Meaning.Support;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks that the meaning of a project's code is read from its files on disk, with no build.
/// </summary>
public sealed class ProjectAnalysisTests
{
    private static string Sample { get; } = """
        using System;
        using Clock = System.DateTime;

        namespace Sample;

        public class Stamp
        {
            public int Now { get; set; }

            public void Run()
            {
                var first = DateTime.Now;
                var second = Clock.Now;
                var third = Now;
            }
        }
        """;

    /// <summary>
    /// The property DateTime.Now is found where it is written, also through an alias, and not at the Now of the sample's own class.
    /// </summary>
    [Fact]
    public void ThePropertyIsFoundAtEachSpellingAndNotAtAnotherNow()
    {
        using(var project = new SampleProject(Sample))
        {
            using(var analysis = new ProjectAnalysis(project.WithRuntime()))
            {
                var facts = analysis.FactsOf(project.SourceFile);

                Assert.Equal("12:30,13:28", PlacesOfUse(facts, "System.DateTime.Now"));
                Assert.Equal("14:21", PlacesOfUse(facts, "Sample.Stamp.Now"));
            }
        }
    }

    /// <summary>
    /// The facts of the workspace are those of the analyzer that a build loads, run over the same code in memory.
    /// </summary>
    [Fact]
    public void TheFactsAgreeWithTheAnalyzerOfTheBuild()
    {
        using(var project = new SampleProject(Sample))
        {
            using(var analysis = new ProjectAnalysis(project.WithRuntime()))
            {
                var sources = new Dictionary<string, string>(StringComparer.Ordinal) { ["Sample.cs"] = Sample };
                var expected = new List<string>(MeaningCompiler.Analyze("Sample", project.Folder, sources).Facts);
                var actual = new List<string>(analysis.FactsOf(project.SourceFile));

                expected.Sort(StringComparer.Ordinal);
                actual.Sort(StringComparer.Ordinal);

                Assert.NotEmpty(actual);
                Assert.Equal(expected, actual);
            }
        }
    }

    /// <summary>
    /// A path that is not one of the project's files is refused by name.
    /// </summary>
    [Fact]
    public void AFileOutsideTheProjectIsRefused()
    {
        using(var project = new SampleProject(Sample))
        {
            using(var analysis = new ProjectAnalysis(project.WithRuntime()))
            {
                var other = Path.Combine(project.Folder, "Other.cs");

                Assert.Contains("Other.cs", RefusalOfFacts(analysis, other), StringComparison.Ordinal);
                Assert.Contains("Other.cs", RefusalOfErrors(analysis, other), StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// A file whose code does not compile, here for lack of references, is told apart from one that does.
    /// </summary>
    [Fact]
    public void AFileThatDoesNotCompileHasErrors()
    {
        using(var project = new SampleProject(Sample))
        {
            using(var without = new ProjectAnalysis(project.WithoutReferences()))
            {
                Assert.NotEmpty(without.ErrorsOf(project.SourceFile));
            }

            using(var with = new ProjectAnalysis(project.WithRuntime()))
            {
                Assert.Empty(with.ErrorsOf(project.SourceFile));
            }
        }
    }

    private static string RefusalOfFacts(ProjectAnalysis analysis, string file)
    {
        try
        {
            analysis.FactsOf(file);
        }
        catch(ArgumentException refused)
        {
            return refused.Message;
        }

        return "FactsOf did not refuse the file";
    }

    private static string RefusalOfErrors(ProjectAnalysis analysis, string file)
    {
        try
        {
            analysis.ErrorsOf(file);
        }
        catch(ArgumentException refused)
        {
            return refused.Message;
        }

        return "ErrorsOf did not refuse the file";
    }

    // The places of one thing used, as the fact writes them (line:column, comma between), over every member that uses it.
    private static string PlacesOfUse(IReadOnlyList<string> facts, string used)
    {
        var places = new List<string>();

        foreach(var fact in facts)
        {
            var fields = TextPieces.PiecesOf(fact.AsSpan(), '|');

            if(string.CompareOrdinal(fields[0], "U") == 0 && string.CompareOrdinal(fields[4], used) == 0)
                places.Add(fields[9]);
        }

        return string.Join(",", places);
    }
}