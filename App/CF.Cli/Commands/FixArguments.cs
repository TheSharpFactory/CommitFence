using System;

namespace CF.Cli.Commands;

/// <summary>
/// What a <c>fix</c> command line says: the rule, the file, whether to write the file, and where the settings are. A
/// wrong line has an error and nothing else.
/// </summary>
internal sealed class FixArguments
{
    private static string ApplyOption { get; } = "--apply";

    private static string SettingsOption { get; } = "--settings";

    private FixArguments()
    {
    }

    public string Error { get; private init; }

    public string RuleId { get; private init; }

    public string File { get; private init; }

    public bool Apply { get; private set; }

    public string SettingsPath { get; private set; }

    public static FixArguments Parse(string[] args)
    {
        if(args.Length < 3 || IsOption(args[1]) || IsOption(args[2]))
            return Wrong("fix needs a rule and a file.");

        var arguments = new FixArguments { RuleId = args[1], File = args[2] };

        for(var i = 3; i < args.Length; i++)
        {
            var error = arguments.ReadOption(args, ref i);

            if(error != null)
                return Wrong(error);
        }

        return arguments;
    }

    private static bool IsOption(string value)
    {
        return string.IsNullOrWhiteSpace(value) || value.StartsWith("--", StringComparison.Ordinal);
    }

    private static FixArguments Wrong(string error)
    {
        return new FixArguments { Error = error };
    }

    private string ReadOption(string[] args, ref int position)
    {
        var option = args[position];

        if(string.CompareOrdinal(option, ApplyOption) == 0)
            return ReadApply();

        if(string.CompareOrdinal(option, SettingsOption) != 0)
            return $"'{option}' is not understood here.";

        if(SettingsPath != null)
            return $"{SettingsOption} was given twice.";

        if(position + 1 >= args.Length || IsOption(args[position + 1]))
            return $"{SettingsOption} needs one value.";

        position++;
        SettingsPath = args[position];

        return null;
    }

    private string ReadApply()
    {
        if(Apply)
            return $"{ApplyOption} was given twice.";

        Apply = true;

        return null;
    }
}