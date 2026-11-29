using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.Cli.Commands;

/// <summary>
/// Reads the arguments of the rules command one at a time: options anywhere, the rest in order. Options a subcommand
/// does not use are refused rather than ignored.
/// </summary>
internal sealed class RulesArgumentsReader
{
    private static readonly string[] _optionsWithValue = new string[] { "--settings", "--language", "--for", "--severity", "--title", "--where", "--require", "--paths", "--message", "--why", "--before" };

    private readonly string[] _args;
    private readonly List<string> _positionals = new List<string>();
    private readonly RuleFieldArguments _fields = new RuleFieldArguments();
    private string _settingsPath;
    private string _before;
    private int _position;

    public RulesArgumentsReader(string[] args)
    {
        _args = args;
    }

    private static string OptionStart { get; } = "--";
    private static string StandardInput { get; } = "-";

    public RulesArguments Read()
    {
        for(_position = 1; _position < _args.Length; _position++)
        {
            var error = ReadCurrent();

            if(error != null)
                return Fail(error);
        }

        return Build();
    }

    private string ReadCurrent()
    {
        var argument = _args[_position];

        if(!argument.StartsWith(OptionStart, StringComparison.Ordinal))
        {
            _positionals.Add(argument);
            return null;
        }

        if(argument == "--forbid")
        {
            _fields.Forbid = true;
            return null;
        }

        if(argument == "--no-where")
        {
            _fields.NoWhere = true;
            return null;
        }

        if(argument == "--no-paths")
        {
            _fields.NoPaths = true;
            return null;
        }

        if(argument == "--no-message")
        {
            _fields.NoMessage = true;
            return null;
        }

        if(argument == "--no-why")
        {
            _fields.NoWhy = true;
            return null;
        }

        return ReadWithValue(argument);
    }

    private string ReadWithValue(string option)
    {
        if(!_optionsWithValue.Contains(option))
            return $"'{option}' is not understood here.";

        if(_position + 1 >= _args.Length)
            return $"{option} needs a value.";

        _position++;
        return Store(option, _args[_position]);
    }

    private string Store(string option, string value)
    {
        if(option == "--paths")
            return StorePaths(value);

        if(option == "--severity")
            return StoreSeverity(value);

        if(option == "--where" || option == "--require")
            return StoreCondition(option, value);

        return StoreText(option, value);
    }

    /// <summary>
    /// Keeps the value of an option that takes a text and may be given once.
    /// </summary>
    private string StoreText(string option, string value)
    {
        if(TextGivenFor(option) != null)
            return $"{option} is given twice.";

        KeepText(option, value);
        return null;
    }

    private string TextGivenFor(string option)
    {
        if(option == "--settings")
            return _settingsPath;

        if(option == "--before")
            return _before;

        if(option == "--language")
            return _fields.Language;

        if(option == "--for")
            return _fields.ArtifactType;

        if(option == "--title")
            return _fields.Title;

        if(option == "--message")
            return _fields.Message;

        return _fields.Why;
    }

    private void KeepText(string option, string value)
    {
        if(option == "--settings")
        {
            _settingsPath = value;
        }
        else if(option == "--before")
        {
            _before = value;
        }
        else if(option == "--language")
        {
            _fields.Language = value;
        }
        else if(option == "--for")
        {
            _fields.ArtifactType = value;
        }
        else if(option == "--title")
        {
            _fields.Title = value;
        }
        else if(option == "--message")
        {
            _fields.Message = value;
        }
        else
        {
            _fields.Why = value;
        }
    }

    private string StorePaths(string value)
    {
        if(_fields.Paths != null)
            return "--paths is given twice.";

        var paths = TrimmedNonEmptyPiecesOf(value, ',');

        if(paths.Count == 0)
            return "--paths needs at least one pattern. To clear the paths of a rule use --no-paths.";

        _fields.Paths = paths;
        return null;
    }

    private string StoreSeverity(string value)
    {
        var severity = ReadSeverity(value);

        if(!severity.HasValue)
            return $"'{value}' is not a severity. Use block or warn.";

        _fields.Severity = severity;
        return null;
    }

    private string StoreCondition(string option, string value)
    {
        var index = value.AsSpan().IndexOfAny("=~<>!");
        var token = index > 0 ? ReadComparison(value.AsSpan(index)) : new ComparisonToken(Comparison.Is, 0);

        if(token.Width == 0)
            return $"{option} takes a condition written property=value, such as braces=false, or use <=, >=, != or ~.";

        var comparison = token.Comparison;
        var property = value.AsSpan(0, index).ToString();
        var operand = value.AsSpan(index + token.Width).ToString();
        var values = new List<string> { operand };

        if(comparison == Comparison.Is || comparison == Comparison.IsNot)
            values = AllPiecesOf(operand, ',');

        if(string.IsNullOrWhiteSpace(property) || HasBlankValue(values))
            return $"{option} '{value}' has an empty property or an empty value. Write property=value, or property=a,b.";

        if(comparison == Comparison.Is && values.Count > 1)
            comparison = Comparison.IsOneOf;

        var draft = new ConditionDraft(property, values, comparison);

        if(option == "--where")
        {
            if(_fields.Where == null)
                _fields.Where = new List<ConditionDraft>();

            _fields.Where.Add(draft);
        }
        else
        {
            if(_fields.Require == null)
                _fields.Require = new List<ConditionDraft>();

            _fields.Require.Add(draft);
        }

        return null;
    }

    private static bool HasBlankValue(List<string> values)
    {
        foreach(var value in values)
        {
            if(string.IsNullOrWhiteSpace(value))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Every piece of the text between the separator, empty ones too, as string.Split gives them.
    /// </summary>
    private static List<string> AllPiecesOf(string text, char separator)
    {
        var pieces = new List<string>();
        var remaining = text.AsSpan();
        var more = true;

        while(more)
        {
            var end = remaining.IndexOf(separator);
            var piece = end < 0 ? remaining : remaining.Slice(0, end);

            more = end >= 0;
            remaining = more ? remaining.Slice(end + 1) : ReadOnlySpan<char>.Empty;
            pieces.Add(piece.ToString());
        }

        return pieces;
    }

    /// <summary>
    /// The pieces of the text between the separator, each without the blanks around it, those that are not empty.
    /// </summary>
    private static List<string> TrimmedNonEmptyPiecesOf(string text, char separator)
    {
        var pieces = new List<string>();

        foreach(var piece in AllPiecesOf(text, separator))
        {
            var trimmed = piece.Trim();

            if(trimmed.Length > 0)
                pieces.Add(trimmed);
        }

        return pieces;
    }

    private static ComparisonToken ReadComparison(ReadOnlySpan<char> text)
    {
        if(text.StartsWith("=", StringComparison.Ordinal))
            return new ComparisonToken(Comparison.Is, 1);

        if(text.StartsWith("~", StringComparison.Ordinal))
            return new ComparisonToken(Comparison.Matches, 1);

        if(text.StartsWith("<=", StringComparison.Ordinal))
            return new ComparisonToken(Comparison.AtMost, 2);

        if(text.StartsWith(">=", StringComparison.Ordinal))
            return new ComparisonToken(Comparison.AtLeast, 2);

        if(text.StartsWith("!=", StringComparison.Ordinal))
            return new ComparisonToken(Comparison.IsNot, 2);

        return new ComparisonToken(Comparison.Is, 0);
    }

    private static Severity? ReadSeverity(string text)
    {
        if(text == "block")
            return Severity.Block;

        return text == "warn" ? Severity.Warn : null;
    }

    private RulesArguments Build()
    {
        if(_positionals.Count == 0)
            return Fail("Use rules list, show, enable, disable, severity, add, set, copy, remove or try.");

        var subcommand = _positionals[0];
        var error = CheckSubcommand(subcommand);

        if(error == null)
            error = CheckBefore(subcommand);

        if(error != null)
            return Fail(error);

        var ruleId = _positionals.Count > 1 ? _positionals[1] : string.Empty;

        return new RulesArguments
        {
            Subcommand = subcommand,
            RuleId = ruleId,
            SettingsPath = _settingsPath,
            Severity = ReadSeverityArgument(subcommand),
            File = ReadFileArgument(subcommand),
            Fields = _fields,
            Before = _before,
            NewRuleId = subcommand == "copy" ? _positionals[2] : null
        };
    }

    private string CheckSubcommand(string subcommand)
    {
        if(subcommand == "list")
            return Expect(subcommand, 0, 0, "rules list takes no other argument.");

        if(subcommand == "show" || subcommand == "enable" || subcommand == "disable" || subcommand == "remove")
            return Expect(subcommand, 1, 1, $"rules {subcommand} takes one rule id.");

        if(subcommand == "severity")
            return CheckSeverity();

        if(subcommand == "try")
            return Expect(subcommand, 1, 2, "rules try takes a rule id and, when the code is not on standard input, a file.");

        if(subcommand == "copy")
            return Expect(subcommand, 2, 2, "rules copy takes the id of the rule to copy and the new rule id.");

        if(subcommand == "add")
            return CheckAdd();

        if(subcommand == "set")
            return CheckSet();

        return $"'{subcommand}' is not a rules command. Use list, show, enable, disable, severity, add, set, copy, remove or try.";
    }

    /// <summary>
    /// The message when a subcommand that takes no options for the parts of a rule has the wrong number of arguments, or
    /// has such options; nothing when it is as it should be.
    /// </summary>
    private string Expect(string subcommand, int minimum, int maximum, string message)
    {
        var error = ExpectCount(minimum, maximum, message);

        if(error != null)
            return error;

        if(!_fields.IsEmpty)
            return $"rules {subcommand} does not take options for the parts of a rule.";

        return null;
    }

    private string ExpectCount(int minimum, int maximum, string message)
    {
        var count = _positionals.Count - 1;

        if(count < minimum || count > maximum)
            return message;

        return null;
    }

    private string CheckBefore(string subcommand)
    {
        return _before != null && subcommand != "add" ? $"rules {subcommand} does not take --before: only rules add puts a rule at a place." : null;
    }

    private string CheckSeverity()
    {
        var error = Expect("severity", 2, 2, "rules severity takes a rule id and block or warn.");

        if(error != null)
            return error;

        return !ReadSeverity(_positionals[2]).HasValue ? $"'{_positionals[2]}' is not a severity. Use block or warn." : null;
    }

    private string CheckSet()
    {
        var error = ExpectCount(1, 1, "rules set takes one rule id and the options to change.");

        if(error != null)
            return error;

        if(_fields.Severity.HasValue)
            return "rules set does not change the severity. Use rules severity ID block or warn.";

        if(_fields.Language != null)
            return "rules set does not take --language: the language of a rule cannot be changed.";

        return _fields.IsEmpty ? "rules set needs at least one option to change." : CheckClearedParts();
    }

    private string CheckClearedParts()
    {
        if(_fields.NoWhere && _fields.Where != null)
            return "--no-where and --where cannot be given together.";

        if(_fields.NoPaths && _fields.Paths != null)
            return "--no-paths and --paths cannot be given together.";

        if(_fields.NoMessage && _fields.Message != null)
            return "--no-message and --message cannot be given together.";

        return _fields.NoWhy && _fields.Why != null ? "--no-why and --why cannot be given together." : null;
    }

    private string CheckAdd()
    {
        var error = ExpectCount(1, 1, "rules add takes one new rule id and the options of the rule.");

        if(error != null)
            return error;

        if(_fields.NoWhere || _fields.NoPaths || _fields.NoMessage || _fields.NoWhy)
            return "rules add does not take --no-where, --no-paths, --no-message or --no-why: a new rule has none of these to clear.";

        if(_fields.ArtifactType == null || _fields.Title == null)
            return "rules add needs --for (the artifact type) and --title, and --require or --forbid.";

        return null;
    }

    private Severity? ReadSeverityArgument(string subcommand)
    {
        return subcommand == "severity" ? ReadSeverity(_positionals[2]) : null;
    }

    private string ReadFileArgument(string subcommand)
    {
        if(subcommand != "try" || _positionals.Count < 3 || _positionals[2] == StandardInput)
            return null;

        return _positionals[2];
    }

    private static RulesArguments Fail(string error)
    {
        return new RulesArguments
        {
            Subcommand = string.Empty,
            RuleId = string.Empty,
            Fields = new RuleFieldArguments(),
            Error = error
        };
    }
}