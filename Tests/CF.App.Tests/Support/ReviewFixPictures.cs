using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Input;
using CF.App.Review;
using CF.App.Tests.Support.Review;
using CF.App.Tests.Support.Screens;
using CF.Integration.Tests;
using Xunit;

namespace CF.App.Tests.Support;

/// <summary>
/// The pictures of the fix of a finding on the Review screen: being prepared, ready with its difference, focused, unavailable,
/// fixed, changed on disk, and refused because the file changed after the fix was prepared.
/// </summary>
internal static class ReviewFixPictures
{
    public static async Task SaveAsync(string folder, string theme, ViewHost host)
    {
        using(var scratch = new TestFolder())
        {
            using(var gate = new ManualResetEventSlim())
            {
                var fixture = new FixReviewFixture(scratch.Path) { Gate = gate };

                using(var shell = new ShellHost(new ShellHostParts
                {
                    FileRules = FixReviewFixture.FileRules,
                    Fixes = fixture,
                    ParentFolder = scratch.Path
                }))
                {
                    File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.Before);
                    shell.Review.Result = new FixtureReviewResult(fixture, false).Answer;

                    var window = host.Window;

                    window.DataContext = shell.Model;
                    window.Height = 1120;
                    shell.Model.ShowReview();
                    await shell.Model.Review.RunCommand.ExecuteAsync(null);

                    var findings = Assert.Single(shell.Model.Review.FileGroups).Findings;
                    var first = findings[0];

                    try
                    {
                        Assert.True(first.IsPreparing);
                        host.Save(folder, $"review-fix-preparing-{theme}-1440.png");
                    }
                    finally
                    {
                        gate.Set();
                    }

                    await first.Preparation;
                    Assert.True(first.HasFix);
                    host.Save(folder, $"review-fix-ready-{theme}-1440.png");
                    window.Width = 760;
                    host.Save(folder, $"review-fix-ready-{theme}-760.png");
                    window.Width = 1440;
                    host.Pump();

                    var difference = host.Find<DiffCode>(ShownControl.Matches);

                    Assert.NotNull(difference);
                    Assert.True(difference.Focus(NavigationMethod.Tab));
                    host.Save(folder, $"review-fix-focus-{theme}-1440.png");

                    first.IsOpen = false;
                    findings[3].IsOpen = true;
                    Assert.True(findings[3].ShowsNoFix);
                    host.Save(folder, $"review-fix-unavailable-{theme}-1440.png");

                    findings[3].IsOpen = false;
                    first.IsOpen = true;
                    await first.ApplyFixCommand.ExecuteAsync(null);
                    Assert.True(first.IsFixed && findings[1].IsFixed);
                    host.Save(folder, $"review-fix-fixed-{theme}-1440.png");

                    findings[2].IsOpen = true;
                    Assert.True(findings[2].FileChanged);
                    host.Save(folder, $"review-fix-changed-{theme}-1440.png");

                    File.WriteAllBytes(fixture.PathToSource, FixReviewFixture.Before);
                    await shell.Model.Review.RunCommand.ExecuteAsync(null);

                    var failed = Assert.Single(shell.Model.Review.FileGroups).Findings[0];

                    await failed.Preparation;
                    File.AppendAllText(fixture.PathToSource, "// Changed outside the review.");
                    await failed.ApplyFixCommand.ExecuteAsync(null);
                    Assert.True(failed.HasFixNotice);
                    Assert.True(failed.IsExcerptStale);
                    Assert.True(failed.HasCode);
                    Assert.Equal("Nothing was written to your file: it changed after the fix was prepared.", failed.FixNoticeText);
                    Assert.False(failed.OffersFix);
                    host.Save(folder, $"review-fix-failed-{theme}-1440.png");
                    window.Height = 900;
                }
            }
        }
    }
}