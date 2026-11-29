using CF.Tests.Toolchain.Support;

namespace CF.Tests.Rules.Support;

/// <summary>
/// Runs a command harness invocation on a background task without capturing a lambda.
/// </summary>
internal sealed class CommandWork
{
    private readonly CommandHarness _commands;
    private readonly string[] _arguments;

    public CommandWork(CommandHarness commands, params string[] arguments)
    {
        _commands = commands;
        _arguments = arguments;
    }

    public CommandResult Run()
    {
        return _commands.Run(_arguments);
    }
}