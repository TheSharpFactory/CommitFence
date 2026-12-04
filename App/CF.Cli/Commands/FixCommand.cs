using System.Globalization;
using System.IO;
using CF.Core.Fixes;
using CF.Core.Review;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>
/// Prepares the fix of one rule in one file from the working file, and with <c>--apply</c> writes it in place. No review is
/// run: the rule and the file are all it needs.
/// </summary>
internal sealed class FixCommand
{
    private readonly IFolderService _folders;
    private readonly IFixService _fixes;
    private readonly CommandEnvironment _environment;

    public FixCommand(IFolderService folders, IFixService fixes, CommandEnvironment environment)
    {
        _folders = folders;
        _fixes = fixes;
        _environment = environment;
    }

    public ExitCode Run(string[] args)
    {
        var arguments = FixArguments.Parse(args);

        if(arguments.Error != null)
            return BadUsage(arguments.Error);

        var opened = _folders.Open(_environment.CurrentFolder);

        if(opened.Repository == null)
            return NoFix("No automatic fix: this folder is not in a git repository.");

        // the path git knows, also from a folder reached through a link
        var file = opened.Repository.PathOf(Path.GetFullPath(arguments.File, _environment.CurrentFolder));
        var request = new FixRequest(opened.Repository, arguments.RuleId, file)
        {
            SettingsPath = arguments.SettingsPath == null ? null : Path.GetFullPath(arguments.SettingsPath, _environment.CurrentFolder)
        };
        var answer = _fixes.SuggestFix(request);

        if(answer.Fix != null)
        {
            var shown = Show(answer.Fix, arguments.Apply);

            WriteNotes(answer, _environment.Output);

            return shown;
        }

        var refused = NoFix(answer.NoFixText, answer.SettingsProblem ? ExitCode.BadSettingsOrUsage : ExitCode.Blocked);

        WriteNotes(answer, _environment.Error);

        return refused;
    }

    // what the reading of the file's project could not tell, printed after the answer as a review prints it
    private static void WriteNotes(FixAnswer answer, TextWriter writer)
    {
        foreach(var note in answer.Notes)
        {
            writer.WriteLine(note);
        }
    }

    private ExitCode Show(Fix fix, bool apply)
    {
        if(apply)
        {
            var applied = _fixes.ApplyFix(fix);

            if(!applied.Succeeded)
            {
                _environment.Error.WriteLine(applied.Reason);
                return ExitCode.Blocked;
            }

            _environment.Output.WriteLine($"Applied the fix to {fix.File}.");
        }
        else
        {
            _environment.Output.Write(fix.Patch);

            if(fix.ByteChanges.Length > 0)
                _environment.Output.WriteLine(fix.ByteChanges);
        }

        foreach(var change in fix.Changes)
        {
            _environment.Output.WriteLine(change);
        }

        foreach(var place in fix.NotFixed)
        {
            _environment.Output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{fix.File}({place.Line},{place.Column}): not fixed: {place.Reason}"));
        }

        return ExitCode.Passed;
    }

    private ExitCode NoFix(string sentence, ExitCode code = ExitCode.Blocked)
    {
        _environment.Error.WriteLine(sentence);
        return code;
    }

    private ExitCode BadUsage(string reason)
    {
        _environment.Error.WriteLine(reason);
        _environment.Error.WriteLine(UsageText.Text);
        return ExitCode.BadSettingsOrUsage;
    }
}