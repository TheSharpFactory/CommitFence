using CF.Core.Ports;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>Shows the structure of a repository or saves one structure edit.</summary>
internal sealed class StructureCommand
{
    private readonly IStructureService _structure;
    private readonly IClock _clock;
    private readonly CommandEnvironment _environment;

    public StructureCommand(IStructureService structure, IClock clock, CommandEnvironment environment)
    {
        _structure = structure;
        _clock = clock;
        _environment = environment;
    }

    public ExitCode Run(string[] args)
    {
        var folder = _environment.CurrentFolder;

        try
        {
            if(args.Length == 2 && args[1] == "show")
            {
                Show(_structure.Show(folder));
                return ExitCode.Passed;
            }

            var change = Edit(folder, args);

            if(change == null)
                return Fail(UsageText.Text);

            _environment.Output.WriteLine(change.Message);
            return ExitCode.Passed;
        }
        catch(SettingsException exception)
        {
            return Fail(SettingsFileName.FormatError(SettingsFileName.PathIn(folder), exception));
        }
        catch(RuleChangeException exception)
        {
            return Fail(exception.Message);
        }
    }

    /// <summary>
    /// The edit the arguments name (structure set, then what to do and its words), or nothing when they name none.
    /// </summary>
    private StructureChange Edit(string folder, string[] args)
    {
        if(args.Length < 4 || args[1] != "set")
            return null;

        var action = args[2];

        if(action == "add-module" && args.Length == 4)
            return _structure.AddModule(folder, args[3]);

        if(action == "rename-module" && args.Length == 5)
            return _structure.RenameModule(folder, args[3], args[4]);

        if(action == "remove-module" && args.Length == 4)
            return _structure.RemoveModule(folder, args[3]);

        if(action == "add-part" && args.Length == 5)
            return _structure.AddPart(folder, args[3], args[4]);

        if(action == "remove-part" && args.Length == 5)
            return _structure.RemovePart(folder, args[3], args[4]);

        if(action == "allow" && args.Length == 5)
            return _structure.SetDirection(folder, args[3], args[4], true);

        if(action == "stop-allowing" && args.Length == 5)
            return _structure.SetDirection(folder, args[3], args[4], false);

        return null;
    }

    private void Show(StructureReport report)
    {
        var output = _environment.Output;

        output.WriteLine("Modules");
        foreach(var module in report.Modules)
        {
            output.WriteLine($"  {module.Name}");
            foreach(var part in module.Parts)
            {
                output.WriteLine($"    {part}");
            }
        }

        output.WriteLine("Allowed directions");
        foreach(var direction in report.AllowedDirections)
        {
            output.WriteLine($"  {direction}");
        }

        output.WriteLine(report.CountSentence);
        output.WriteLine(report.JudgmentSentence(_clock.Now));
        foreach(var breach in report.ActiveBreaches)
        {
            output.WriteLine($"  {breach.Sentence}");
        }
    }

    private ExitCode Fail(string message)
    {
        _environment.Error.WriteLine(message);
        return ExitCode.BadSettingsOrUsage;
    }
}