using System.Collections.Generic;

namespace CF.Cli.Console;

internal sealed record SarifInvocation
{
    public SarifInvocation(bool executionSuccessful, int exitCode, IReadOnlyList<SarifNotification> toolExecutionNotifications)
    {
        ExecutionSuccessful = executionSuccessful;
        ExitCode = exitCode;
        ToolExecutionNotifications = toolExecutionNotifications;
    }

    public bool ExecutionSuccessful { get; }

    public int ExitCode { get; }

    public IReadOnlyList<SarifNotification> ToolExecutionNotifications { get; }
}