using System;
using System.IO;
using CF.Analysis;
using CF.Tests.Analysis.Support;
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
}