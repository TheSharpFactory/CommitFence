using CF.Core.Findings;

namespace CF.Cli.Commands;

/// <summary>
/// The arguments after the word rules: the subcommand, the rule id, what that subcommand also takes, and an optional
/// --settings path.
/// </summary>
internal sealed class RulesArguments
{
    public string Subcommand { get; init; }

    public string RuleId { get; init; }

    public string SettingsPath { get; init; }

    /// <summary>
    /// The severity rules severity was given.
    /// </summary>
    public Severity? Severity { get; init; }

    /// <summary>
    /// The file rules try reads, or nothing for standard input.
    /// </summary>
    public string File { get; init; }

    public RuleFieldArguments Fields { get; init; }

    /// <summary>
    /// The rule that rules add puts the new rule before, or nothing for the end.
    /// </summary>
    public string Before { get; init; }

    /// <summary>
    /// The id rules copy gives the copy.
    /// </summary>
    public string NewRuleId { get; init; }

    public string Error { get; init; }

    public static RulesArguments Parse(string[] args)
    {
        return new RulesArgumentsReader(args).Read();
    }
}