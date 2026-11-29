using System;
using System.Collections.Generic;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>Shows the settings or saves a named strictness preset.</summary>
internal sealed class SettingsCommand
{
    private readonly ISettingsService _settings;
    private readonly CommandEnvironment _environment;

    public SettingsCommand(ISettingsService settings, CommandEnvironment environment)
    {
        _settings = settings;
        _environment = environment;
    }

    public ExitCode Run(string[] args)
    {
        var folder = _environment.CurrentFolder;

        try
        {
            if(args.Length == 2 && args[1] == "show")
            {
                Show(_settings.Show(folder));
            }
            else if(NamesStrictness(args) && Strictness.ReadPreset(args[3]).HasValue)
            {
                var preset = Strictness.ReadPreset(args[3]).Value;

                _environment.Output.WriteLine($"Strictness set to {_settings.SetStrictness(folder, preset).Preset}.");
            }
            else
            {
                return Fail(UsageText.Text);
            }
        }
        catch(SettingsException exception)
        {
            return Fail(SettingsFileName.FormatError(SettingsFileName.PathIn(folder), exception));
        }
        catch(RuleChangeException exception)
        {
            return Fail(exception.Message);
        }

        return ExitCode.Passed;
    }

    private static bool NamesStrictness(string[] args)
    {
        return args.Length == 4 && args[1] == "set" && args[2] == "strictness";
    }

    private void Show(StrictnessReport report)
    {
        var headings = new List<string> { "The file says" };

        foreach(var preset in report.Columns)
        {
            headings.Add(preset == report.Current.Preset ? $"{preset} (in force)" : preset.ToString());
        }

        var widths = new List<int>();

        foreach(var heading in headings)
        {
            widths.Add(Math.Max(heading.Length, "silent, none".Length));
        }

        _environment.Output.WriteLine($"Strictness: {report.Current.Preset}");
        WriteRow(headings, widths);
        foreach(var row in report.Rows)
        {
            var cells = new List<string> { row.Word };

            foreach(var effect in row.Effects)
            {
                cells.Add(EffectWord(effect));
            }

            WriteRow(cells, widths);
        }

        _environment.Output.WriteLine(report.CountSentence);
    }

    private void WriteRow(List<string> cells, List<int> widths)
    {
        var padded = new List<string>();

        for(var i = 0; i < cells.Count; i++)
        {
            padded.Add(cells[i].PadRight(widths[i]));
        }

        _environment.Output.WriteLine(string.Join("  ", padded).TrimEnd());
    }

    private static string EffectWord(Severity? severity)
    {
        if(severity == Severity.Block)
            return "Blocks";

        if(severity == Severity.Warn)
            return "Warns";

        return "Off";
    }

    private ExitCode Fail(string message)
    {
        _environment.Error.WriteLine(message);
        return ExitCode.BadSettingsOrUsage;
    }
}