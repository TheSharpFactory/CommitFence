using System;
using System.Collections.Generic;
using System.Linq;

namespace CF.Cli.Commands;

/// <summary>
/// Reads the arguments of the review command once, into what was given, and only then, when the form is known, says
/// what the plain arguments mean: the files of --files, the one target of --all, and nothing in any other form. --unstaged
/// reviews what the working folder changed and git add has not staged, so it stands alone beside --settings, --format and
/// --output.
/// </summary>
internal sealed class ReviewArgumentsReader
{
    private static string SettingsOption { get; } = "--settings";
    private static string FilesOption { get; } = "--files";
    private static string StagedOption { get; } = "--staged";
    private static string UnstagedOption { get; } = "--unstaged";
    private static string QuickOption { get; } = "--quick";
    private static string HookOption { get; } = "--hook";
    private static string PushOption { get; } = "--push";
    private static string BaseOption { get; } = "--base";
    private static string AllOption { get; } = "--all";
    private static string HeadOption { get; } = "--head";
    private static string FormatOption { get; } = "--format";
    private static string OutputOption { get; } = "--output";
    private static string TextFormat { get; } = "text";
    private static string PromptFormat { get; } = "prompt";
    private static string SarifFormat { get; } = "sarif";
    private static string PrePushHook { get; } = "pre-push";
    private static string DefaultHead { get; } = "HEAD";
    private static int HookValueCount { get; } = 3;

    private static readonly string[] _forms = new string[] { FilesOption, StagedOption, UnstagedOption, HookOption, PushOption, BaseOption, AllOption };

    private static readonly string[] _optionsWithValue = new string[] { SettingsOption, BaseOption, HeadOption, FormatOption, OutputOption };

    private readonly string[] _args;
    private int _position;

    public ReviewArgumentsReader(string[] args)
    {
        _args = args;
    }

    public ReviewArgumentsResult Read()
    {
        var given = new GivenArguments();

        for(_position = 1; _position < _args.Length; _position++)
        {
            var error = ReadCurrent(given);

            if(error != null)
                return ReviewArgumentsResult.Wrong(error);
        }

        var decided = Decide(given);

        if(decided.Arguments != null)
        {
            decided.Arguments.AsPrompt = given.Values.TryGetValue(FormatOption, out var format) && format == PromptFormat;
            decided.Arguments.AsSarif = format == SarifFormat;
            decided.Arguments.OutputPath = given.Values.GetValueOrDefault(OutputOption);
            decided.Arguments.Quick = given.PreCommit || given.Options.Contains(QuickOption);
        }

        return decided;
    }

    private string ReadCurrent(GivenArguments given)
    {
        var argument = _args[_position];

        if(!argument.StartsWith("--", StringComparison.Ordinal))
        {
            given.Plain.Add(argument);
            return null;
        }

        if(!_forms.Contains(argument) && !_optionsWithValue.Contains(argument) && argument != QuickOption)
            return $"'{argument}' is not understood here.";

        if(!given.Options.Add(argument))
            return $"{argument} was given twice.";

        if(argument == HookOption)
            return ReadHook(given);

        return _optionsWithValue.Contains(argument) ? ReadValue(given, argument) : null;
    }

    private string ReadValue(GivenArguments given, string option)
    {
        // an option where the value should stand is a forgotten value, never the value
        var isWithoutValue = _position + 1 >= _args.Length || _args[_position + 1].StartsWith("--", StringComparison.Ordinal);

        if(isWithoutValue)
            return $"{option} needs one value.";

        _position++;
        given.Values[option] = _args[_position];
        return null;
    }

    private string ReadHook(GivenArguments given)
    {
        if(_position + 1 < _args.Length && _args[_position + 1] == "pre-commit")
        {
            given.PreCommit = true;
            _position++;
            return null;
        }

        if(_position + HookValueCount >= _args.Length || _args[_position + 1] != PrePushHook)
            return "--hook needs pre-push, the remote's name and the remote's address, as git gives them to the hook.";

        given.RemoteName = _args[_position + 2];
        given.RemoteUrl = _args[_position + 3];
        _position += HookValueCount;
        return null;
    }

    private static ReviewArgumentsResult Decide(GivenArguments given)
    {
        if(given.Values.TryGetValue(FormatOption, out var format) && format != TextFormat && format != PromptFormat && format != SarifFormat)
            return ReviewArgumentsResult.Wrong($"--format knows three words: {TextFormat}, the default, {PromptFormat} and {SarifFormat}; '{format}' is not one of them.");

        var besideUnstaged = FindWhatStandsBesideUnstaged(given);

        if(besideUnstaged != null)
            return ReviewArgumentsResult.Wrong(besideUnstaged);

        var besideAll = FindWhatStandsBesideAll(given);

        if(besideAll != null)
            return ReviewArgumentsResult.Wrong(besideAll);

        var forms = FindForms(given);

        if(forms.Count != 1)
            return ReviewArgumentsResult.Wrong("review needs exactly one of --files, --staged, --unstaged, --hook, --push, --base or --all.");

        if(given.Options.Contains(HeadOption) && !given.Options.Contains(BaseOption))
            return ReviewArgumentsResult.Wrong("--head needs --base.");

        if(given.Options.Contains(QuickOption) && forms[0] != StagedOption && forms[0] != FilesOption && forms[0] != AllOption && !given.PreCommit)
            return ReviewArgumentsResult.Wrong("--quick needs --staged, --files, --all or --hook pre-commit.");

        return DecideForm(given, forms[0]);
    }

    /// <summary>
    /// The forms the arguments named, in the order the forms are listed.
    /// </summary>
    private static List<string> FindForms(GivenArguments given)
    {
        var forms = new List<string>();

        foreach(var form in _forms)
        {
            if(given.Options.Contains(form))
                forms.Add(form);
        }

        return forms;
    }

    private static ReviewArgumentsResult DecideForm(GivenArguments given, string form)
    {
        given.Values.TryGetValue(SettingsOption, out var settingsPath);

        if(form == FilesOption)
        {
            if(given.Plain.Count == 0)
                return ReviewArgumentsResult.Wrong("review needs --files with at least one path.");

            return ReviewArgumentsResult.Valid(ReviewArguments.ForFiles(given.Plain, settingsPath));
        }

        if(form == AllOption)
            return DecideAll(given, settingsPath);

        var refused = RefusePlainArguments(given);

        if(refused != null)
            return refused;

        return ReviewArgumentsResult.Valid(CreateForm(given, form, settingsPath));
    }

    private static ReviewArgumentsResult DecideAll(GivenArguments given, string settingsPath)
    {
        if(given.Plain.Count > 1)
            return ReviewArgumentsResult.Wrong($"--all takes at most one folder or project file, and got '{given.Plain[0]}' and '{given.Plain[1]}'.");

        return ReviewArgumentsResult.Valid(ReviewArguments.ForAll(given.Plain.Count == 0 ? string.Empty : given.Plain[0], settingsPath));
    }

    private static ReviewArguments CreateForm(GivenArguments given, string form, string settingsPath)
    {
        if(form == PushOption)
            return ReviewArguments.ForPush(settingsPath, given.Values.GetValueOrDefault(HeadOption, string.Empty));

        if(form == UnstagedOption)
            return ReviewArguments.ForUnstaged(settingsPath);

        if(form == HookOption)
            return given.PreCommit ? ReviewArguments.ForStaged(settingsPath) : ReviewArguments.ForHook(given.RemoteName, given.RemoteUrl, settingsPath);

        if(form == BaseOption)
        {
            var head = DefaultHead;

            if(given.Values.TryGetValue(HeadOption, out var givenHead) && givenHead != null)
                head = givenHead;

            return ReviewArguments.ForRange(given.Values[BaseOption], head, settingsPath);
        }

        return ReviewArguments.ForStaged(settingsPath);
    }

    /// <summary>
    /// A plain argument in a form that takes none is not understood.
    /// </summary>
    private static ReviewArgumentsResult RefusePlainArguments(GivenArguments given)
    {
        return given.Plain.Count == 0 ? null : ReviewArgumentsResult.Wrong($"'{given.Plain[0]}' is not understood here.");
    }

    /// <summary>
    /// What --unstaged cannot be combined with: another scope, a revision, a hook's arguments or --quick, and no file or folder
    /// either, since it reviews every changed file git shows in the working folder.
    /// </summary>
    private static string FindWhatStandsBesideUnstaged(GivenArguments given)
    {
        if(!given.Options.Contains(UnstagedOption))
            return null;

        foreach(var other in new string[] { FilesOption, StagedOption, HookOption, PushOption, BaseOption, AllOption, HeadOption, QuickOption })
        {
            if(given.Options.Contains(other))
                return $"--unstaged stands alone: it cannot be combined with {other}.";
        }

        if(given.Plain.Count != 0)
            return $"--unstaged takes no file or folder: it reviews every change git add has not staged, and '{given.Plain[0]}' is not understood here.";

        return null;
    }

    /// <summary>
    /// What --all cannot be combined with: it stands alone, and a hook never runs it.
    /// </summary>
    private static string FindWhatStandsBesideAll(GivenArguments given)
    {
        if(!given.Options.Contains(AllOption))
            return null;

        if(given.Options.Contains(HookOption) || given.Options.Contains(PushOption))
            return "--all is never run by a hook: a hook reviews what is being pushed, and the whole of a folder is reviewed on command.";

        foreach(var other in new string[] { StagedOption, BaseOption, FilesOption, HeadOption })
        {
            if(given.Options.Contains(other))
                return $"--all stands alone: it cannot be combined with {other}.";
        }

        return null;
    }
}