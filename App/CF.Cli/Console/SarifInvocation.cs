using System.Collections.Generic;

namespace CF.Cli.Console;

internal sealed record SarifInvocation(
    bool ExecutionSuccessful,
    int ExitCode,
    IReadOnlyList<SarifNotification> ToolExecutionNotifications);