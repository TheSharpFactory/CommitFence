using System;
using System.Collections.Generic;
using CF.Core.Review;
using CF.Tests.Meaning.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// What a review says when a project of the tree does not build.
/// </summary>
public sealed class FailedBuildReviewTests
{
    private static readonly string[] _sources = new string[] { "Shop/Order.cs" };

    private static string Settings()
    {
        return "{ \"rules\": [ " + MeaningSettings.MethodAccessRule + ", " + MeaningSettings.ClockRule + " ], \"structure\": { \"modules\": { \"shop\": [ \"folder:Shop/**\" ], \"other\": [ \"folder:Other/**\" ] }, \"directions\": { \"allow\": [ \"shop -> other\" ] } } }";
    }

    /// <summary>Every rule that needs the build gets the one reason, and the summary says to fix the build first.</summary>
    [Fact]
    public void AFailedBuildGivesEveryRuleThatNeedsItTheSameReasonAndTheAdviceToFixItFirst()
    {
        var project = new FakeProject("Shop/Shop.csproj", new FakeUnit("net11.0", _sources, new List<string>()));

        using(var fixture = new FakeBuildFixture(Settings(), project))
        {
            var log = new SarifLogText().Rule("CS0103", "error", true).Result("CS0103", "error", "The name does not exist in the current context.", new SarifResultPlace(fixture.FullPath("Shop/Order.cs"), 7, 5)).Closing("any", 1);

            fixture.Dotnet.BuildAnswerFor = new FixedBuildAnswer(new BuildAnswer(1, log.ToString())).Answer;

            var review = fixture.Review(ReviewHarness.Changed("Shop/Order.cs"));
            var reason = "the build fails, so nothing is known about what the code refers to. Fix the build first: Shop (net11.0): 1 compile error";

            Assert.Equal(ExitCode.Blocked, review.ExitCode);
            Assert.Contains("TEAM011 was not run: " + reason, review.Skipped, StringComparer.Ordinal);
            Assert.Contains("TEAM012 was not run: " + reason, review.Skipped, StringComparer.Ordinal);
            Assert.Contains("ARCH001 was not run: " + reason, review.Skipped, StringComparer.Ordinal);
            Assert.Equal("the build fails: 1 compile error", BuildCoverage.SingleNamed(review.Coverage, "Shop (net11.0)").Reason);
            Assert.EndsWith(" The build fails, so 3 rules that need it were not run: fix the build first, then review again.", review.Summary, StringComparison.Ordinal);
        }
    }
}