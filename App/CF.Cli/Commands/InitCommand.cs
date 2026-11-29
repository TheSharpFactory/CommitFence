using CF.Core.Review;
using CF.Core.Services;
using CF.Core.Setup;

namespace CF.Cli.Commands;

/// <summary>Sets up a repository's settings and hook.</summary>
internal sealed class InitCommand
{
    private readonly ISetupService _setup;
    private readonly CommandEnvironment _environment;

    public InitCommand(ISetupService setup, CommandEnvironment environment)
    {
        _setup = setup;
        _environment = environment;
    }

    public ExitCode Run(string[] args)
    {
        HookKind? hook = null;
        var print = false;

        for(var index = 1; index < args.Length; index++)
        {
            if(args[index] == "--print" && !print)
            {
                print = true;
                continue;
            }

            if(args[index] != "--hook" || hook.HasValue || index + 1 == args.Length)
                return WrongUsage();

            index++;
            hook = ReadHookKind(args[index]);

            if(!hook.HasValue)
                return WrongUsage();
        }

        var kind = hook.HasValue ? hook.Value : HookKind.PrePush;

        return new SetupCommand(_environment.Output, _environment.Error)
            .Show(_setup.Init(_environment.CurrentFolder, kind, print));
    }

    private static HookKind? ReadHookKind(string word)
    {
        if(word == "pre-push")
            return HookKind.PrePush;

        if(word == "pre-commit")
            return HookKind.PreCommit;

        return null;
    }

    private ExitCode WrongUsage()
    {
        _environment.Error.WriteLine("Usage: commitfence init [--hook pre-push|pre-commit] [--print]");
        return ExitCode.BadSettingsOrUsage;
    }
}