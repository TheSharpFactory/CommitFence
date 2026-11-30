using System;
using CF.Core.Review;
using CF.Tests.Review.Support;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// Trying a rule that needs to know what the code means: the sample is read with no build, and only the rules that a
/// build alone can judge still say so.
/// </summary>
public sealed class TryMeaningRuleTests
{
    private static string TupleSample { get; } = """
        namespace Demo;

        public class Pair
        {
            public object Make()
            {
                var pair = System.Tuple.Create(1, 2);

                return pair;
            }
        }
        """;

    private static string ClockSample { get; } = """
        using Clock = System.DateTime;

        namespace Demo;

        public class Stamp
        {
            public int Now { get; set; }

            public object Read()
            {
                var now = Clock.Now;

                return now;
            }
        }
        """;

    private static string OwnNowSample { get; } = """
        namespace Demo;

        public class Stamp
        {
            public int Now { get; set; }

            public int Own()
            {
                return Now;
            }
        }
        """;

    /// <summary>
    /// A rule about System.Tuple, tried on code that uses it, breaks it at the line of the use, with no build.
    /// </summary>
    [Fact]
    public void ARuleAboutWhatTheCodeMeansIsTriedWithNoBuild()
    {
        using(var fixture = RulesFixture.Canonical(ReviewSources.NoSystemTuple))
        {
            var result = fixture.Commands.RunWithInput(TupleSample, "rules", "try", "CR17-3");
            var location = $"stdin({ReviewSources.LineOf(TupleSample, "Tuple.Create")},";

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            Assert.Contains(location, result.Output, StringComparison.Ordinal);
            Assert.Contains("breaks it", result.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("cannot be tried", result.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A statement pasted on its own, as the Try it panel receives it, is read for what it means as well.
    /// </summary>
    [Fact]
    public void AStatementPastedOnItsOwnIsTriedWithNoBuild()
    {
        using(var fixture = RulesFixture.Canonical(ReviewSources.NoSystemTuple))
        {
            var result = fixture.Commands.RunWithInput("var pair = System.Tuple.Create(1, 2);", "rules", "try", "CR17-3");

            Assert.Equal(ExitCode.Passed, result.ExitCode);
            Assert.Contains("stdin(1,", result.Output, StringComparison.Ordinal);
            Assert.Contains("breaks it", result.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The property reached through an alias of the type is found; a property of the same name on another class is not.
    /// </summary>
    [Fact]
    public void ThePropertyIsFoundThroughAnAliasAndNotOnAnotherClass()
    {
        using(var fixture = RulesFixture.Canonical(RulesFixture.ClockRule))
        {
            var alias = fixture.Commands.RunWithInput(ClockSample, "rules", "try", "TEAM012");
            var own = fixture.Commands.RunWithInput(OwnNowSample, "rules", "try", "TEAM012");
            var location = $"stdin({ReviewSources.LineOf(ClockSample, "Clock.Now")},";

            Assert.Equal(ExitCode.Passed, alias.ExitCode);
            Assert.Contains(location, alias.Output, StringComparison.Ordinal);
            Assert.Contains("breaks it", alias.Output, StringComparison.Ordinal);
            Assert.Equal(ExitCode.Passed, own.ExitCode);
            Assert.Contains("0 breaks it", own.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A rule about the compiler's warnings still cannot be tried on sample code, and says that it is the warnings.
    /// </summary>
    [Fact]
    public void ARuleAboutTheCompilersWarningsStillCannotBeTried()
    {
        using(var fixture = RulesFixture.Canonical(RulesFixture.WarningRule))
        {
            var result = fixture.Commands.RunWithInput(TupleSample, "rules", "try", "CR25-4");

            Assert.Equal(ExitCode.Incomplete, result.ExitCode);
            Assert.Contains("cannot be tried on sample code", result.Output, StringComparison.Ordinal);
            Assert.Contains("compiler's warnings", result.Output, StringComparison.Ordinal);
        }
    }
}