using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using CF.Core.Ports;

namespace CF.Adapters.Machine;

/// <summary>
/// Starts programs on the machine the product runs on. A program that runs past its time limit is stopped together with
/// every process it started.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    /// <summary>
    /// The name of an environment variable that caps every time limit, in whole seconds. It exists so that a check can
    /// see a hung program stopped within seconds instead of minutes; a hook never needs it.
    /// </summary>
    public static string LimitCapVariable { get; } = "COMMITFENCE_PROCESS_LIMIT_SECONDS";

    private static readonly UTF8Encoding _utf8WithoutMark = new UTF8Encoding(false);
    private static readonly TimeSpan _graceAfterStop = TimeSpan.FromSeconds(5);

    /// <inheritdoc />
    public ProcessResult Run(ProcessRequest request)
    {
        try
        {
            using(var process = Process.Start(CreateStartInfo(request)))
            {
                if(process == null)
                    return new ProcessResult(-1, string.Empty, $"{request.FileName} could not be started.");

                return Complete(process, request);
            }
        }
        catch(Exception exception) when(IsStartFailure(exception))
        {
            return new ProcessResult(-1, string.Empty, $"{request.FileName} could not be started: {exception.Message}");
        }
    }

    private static bool IsStartFailure(Exception exception)
    {
        return exception is Win32Exception || exception is InvalidOperationException || exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is NotSupportedException;
    }

    private static ProcessStartInfo CreateStartInfo(ProcessRequest request)
    {
        var startInfo = new ProcessStartInfo(request.FileName)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardInputEncoding = _utf8WithoutMark,
            StandardOutputEncoding = _utf8WithoutMark,
            StandardErrorEncoding = _utf8WithoutMark
        };

        foreach(var argument in request.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        if(request.WorkingFolder != null)
            startInfo.WorkingDirectory = request.WorkingFolder;

        if(request.Environment == null)
            return startInfo;

        foreach(var variable in request.Environment)
        {
            ApplyVariable(startInfo, variable.Key, variable.Value);
        }

        return startInfo;
    }

    private static void ApplyVariable(ProcessStartInfo startInfo, string name, string value)
    {
        if(value == null)
        {
            startInfo.Environment.Remove(name);
        }
        else
        {
            startInfo.Environment[name] = value;
        }
    }

    private static ProcessResult Complete(Process process, ProcessRequest request)
    {
        var limit = CapLimit(request.TimeLimit);
        var clock = Stopwatch.StartNew();
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        var inputWork = new StandardInputWork(process, request.StandardInput);
        var input = Task.Run(inputWork.Run);
        var tasks = new Task[] { output, error, input };

        var ended = process.WaitForExit(limit);

        if(ended && Task.WaitAll(tasks, Remaining(limit, clock)))
            return new ProcessResult(process.ExitCode, output.Result, error.Result);

        var running = new RunningProgram
        {
            Process = process,
            Request = request,
            Limit = limit,
            Output = output,
            Error = error,
            Tasks = tasks
        };

        return StopAndDescribe(running, ended);
    }

    private static TimeSpan CapLimit(TimeSpan limit)
    {
        var text = Environment.GetEnvironmentVariable(LimitCapVariable);

        if(int.TryParse(text, out var seconds) && seconds > 0 && TimeSpan.FromSeconds(seconds) < limit)
            return TimeSpan.FromSeconds(seconds);

        return limit;
    }

    private static TimeSpan Remaining(TimeSpan limit, Stopwatch clock)
    {
        var remaining = limit - clock.Elapsed;

        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    private static ProcessResult StopAndDescribe(RunningProgram running, bool ended)
    {
        StopWithEverythingItStarted(running.Process);
        Task.WaitAll(running.Tasks, _graceAfterStop);

        var fileName = running.Request.FileName;
        var seconds = (int)Math.Ceiling(running.Limit.TotalSeconds);
        var message = ended ? $"{fileName} ended, but something it started kept its output open for more than {seconds} seconds; its output is not complete." : $"{fileName} did not finish within {seconds} seconds and was stopped.";
        var written = running.Output.IsCompletedSuccessfully ? running.Output.Result : string.Empty;
        var errorText = running.Error.IsCompletedSuccessfully ? running.Error.Result : string.Empty;

        return new ProcessResult(-2, written, (message + " " + errorText).TrimEnd(), true);
    }

    private static void StopWithEverythingItStarted(Process process)
    {
        try
        {
            process.Kill(true);
            process.WaitForExit(_graceAfterStop);
        }
        catch(Exception exception) when(exception is InvalidOperationException || exception is Win32Exception || exception is NotSupportedException)
        {
            // the program ended by itself in the meantime, or the machine refuses to stop it; the caller is told that
            // it timed out either way
        }
    }
}