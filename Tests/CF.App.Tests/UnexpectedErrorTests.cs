using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using CF.App.Rules;
using CF.App.Shell;
using CF.App.Tests.Support;
using CF.Core.Changes;
using CF.Core.Review;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// An error nobody expected never closes the window: a review that throws, the listing of the rules of .editorconfig that throws,
/// an error on the interface's thread, an error in a task nobody waited for, and an error that ends the start. Each is written to
/// the crash log (a scratch one) and shown in words the person can read.
/// </summary>
public sealed class UnexpectedErrorTests
{
    private static ReviewResult ReviewThatThrows(ReviewScope scope)
    {
        throw new InvalidOperationException("the review fell over");
    }

    private static void BreakTheFileListing(RuleServiceDouble service)
    {
        var gate = new ManualResetEventSlim();

        gate.Dispose();
        service.FileListingGate = gate;
    }

    private static void ThrowOnTheInterfaceThread()
    {
        throw new InvalidOperationException("a handler fell over");
    }

    private static int ThrowWhileStarting(string[] args)
    {
        throw new InvalidOperationException("the services could not be put together");
    }

    private static int StartAndEndWell(string[] args)
    {
        return 0;
    }

    /// <summary>
    /// A review that throws an error nobody expected puts a banner on the screen that says where the details are, sets the verdict
    /// back to what it showed before the run, and leaves the screen ready to run again.
    /// </summary>
    [AvaloniaFact]
    public async Task ReviewThatThrowsShowsTheBannerAndLeavesTheScreenUsable()
    {
        using(var errors = new ScratchErrors())
        using(var host = new ReviewHost())
        {
            var kindBefore = host.Model.Verdict.Kind;

            host.Review.Result = ReviewThatThrows;
            await host.RunAsync();

            Assert.True(host.Model.HasBanner);
            Assert.False(host.Model.BannerOffersSettingsFile);
            Assert.Contains(errors.Log.Location, host.Model.BannerText, StringComparison.Ordinal);
            Assert.Equal(kindBefore, host.Model.Verdict.Kind);
            Assert.False(host.Model.IsBusy);
            Assert.True(host.Model.RunCommand.CanExecute(null));
            Assert.Contains("the review fell over", errors.LogText(), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// When the listing of the rules of .editorconfig throws an error nobody expected, the group arrives with a note that says what
    /// failed and where the details are, instead of waiting for ever.
    /// </summary>
    [AvaloniaFact]
    public async Task FileRulesListingThatThrowsShowsItsProblemInTheGroup()
    {
        using(var errors = new ScratchErrors())
        using(var host = new RulesHost(prepare: BreakTheFileListing))
        {
            await host.Loaded;

            Assert.True(host.Model.FileRulesAreRead);
            Assert.True(ShowsNoteWith(host.Model, errors.Log.Location));
            Assert.Contains("ObjectDisposedException", errors.LogText(), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// An error nobody handled on the interface's thread is written to the log, shown as a notice, and marked as handled so that
    /// the program goes on.
    /// </summary>
    [AvaloniaFact]
    public void ErrorOnTheInterfaceThreadIsLoggedShownAndHandled()
    {
        using(var errors = new ScratchErrors())
        {
            var notice = new ErrorNoticeViewModel();
            var guard = new ErrorGuard(errors.Report, notice);

            guard.Install();

            try
            {
                Dispatcher.UIThread.Post(ThrowOnTheInterfaceThread);
                Dispatcher.UIThread.RunJobs();
            }
            finally
            {
                guard.Uninstall();
            }

            Assert.True(notice.IsShown);
            Assert.Contains(errors.Log.Location, notice.Text, StringComparison.Ordinal);
            Assert.Contains("a handler fell over", errors.LogText(), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// An error in a background task that nobody waited for is written to the log, marked as observed, and shown as a notice on the
    /// interface's thread.
    /// </summary>
    [AvaloniaFact]
    public void ErrorInAnUnobservedTaskIsLoggedObservedAndShown()
    {
        using(var errors = new ScratchErrors())
        {
            var notice = new ErrorNoticeViewModel();
            var guard = new ErrorGuard(errors.Report, notice);
            var failure = new AggregateException(new InvalidOperationException("a task fell over"));
            var arguments = new UnobservedTaskExceptionEventArgs(failure);

            guard.OnUnobservedTask(null, arguments);
            Dispatcher.UIThread.RunJobs();

            Assert.True(arguments.Observed);
            Assert.True(notice.IsShown);
            Assert.Contains("a task fell over", errors.LogText(), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// An error that ends the start (the services could not be put together) is written to the crash log and the program ends
    /// with exit code 1.
    /// </summary>
    [Fact]
    public void ErrorWhileStartingIsLoggedAndEndsWithExitCodeOne()
    {
        using(var errors = new ScratchErrors())
        {
            var guard = new StartupGuard(errors.Log);

            var exitCode = guard.Run(Array.Empty<string>(), ThrowWhileStarting);

            Assert.Equal(1, exitCode);
            Assert.Contains("the services could not be put together", errors.LogText(), StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A start that ends well keeps its own exit code and writes nothing to the crash log.
    /// </summary>
    [Fact]
    public void StartThatEndsWellKeepsItsExitCodeAndLogsNothing()
    {
        using(var errors = new ScratchErrors())
        {
            var guard = new StartupGuard(errors.Log);

            var exitCode = guard.Run(Array.Empty<string>(), StartAndEndWell);

            Assert.Equal(0, exitCode);
            Assert.Equal(string.Empty, errors.LogText());
        }
    }

    private static bool ShowsNoteWith(RulesViewModel model, string words)
    {
        foreach(var item in model.Items)
        {
            if(item is GroupNoteViewModel note && note.Text.Contains(words, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}