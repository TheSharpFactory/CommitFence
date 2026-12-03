using CF.Core.Ports;

namespace CF.Core.Fixes;

/// <summary>The rule and the file to fix, in the working folder of a repository.</summary>
public sealed record FixRequest
{
    /// <summary>
    /// Creates the request.
    /// </summary>
    /// <param name="repository">The repository the file is in.</param>
    /// <param name="ruleId">The identifier of the rule to fix for.</param>
    /// <param name="file">The path of the file relative to the repository, with forward slashes.</param>
    public FixRequest(RepositoryLocation repository, string ruleId, string file)
    {
        Repository = repository;
        RuleId = ruleId;
        File = file;
    }

    /// <summary>The repository the file is in.</summary>
    public RepositoryLocation Repository { get; }

    /// <summary>The identifier of the rule to fix for.</summary>
    public string RuleId { get; }

    /// <summary>The path of the file relative to the repository, with forward slashes.</summary>
    public string File { get; }

    /// <summary>The full path of the settings file to read the rules from; nothing for the one at the top of the repository.</summary>
    public string SettingsPath { get; init; }
}