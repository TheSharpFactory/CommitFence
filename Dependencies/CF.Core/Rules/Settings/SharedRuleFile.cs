using System.Collections.Generic;

namespace CF.Core.Rules.Settings;

/// <summary>
/// A shared rule file a repository extends, once read: the rules it holds, in its order.
/// </summary>
public sealed class SharedRuleFile
{
    /// <summary>
    /// Creates the shared file.
    /// </summary>
    /// <param name="path">The path as written in the repository settings.</param>
    /// <param name="fullPath">The absolute path of the shared file.</param>
    /// <param name="requires">The minimum version the file requires, or null.</param>
    /// <param name="rules">The rules in file order.</param>
    public SharedRuleFile(string path, string fullPath, string requires, IReadOnlyList<RuleDefinition> rules)
    {
        Path = path;
        FullPath = fullPath;
        Requires = requires;
        Rules = rules;
    }

    /// <summary>
    /// The path as the repository's <c>extends</c> writes it.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// The full path of the file that was read.
    /// </summary>
    public string FullPath { get; }

    /// <summary>
    /// The lowest version of the product the shared file accepts; nothing when it does not say.
    /// </summary>
    public string Requires { get; }

    /// <summary>
    /// The rules of the file, in its order.
    /// </summary>
    public IReadOnlyList<RuleDefinition> Rules { get; }
}