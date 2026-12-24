using System;
using System.Collections.Generic;
using CF.Analysis.Style;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.Analysis;

/// <summary>
/// What one analysis of a folder judges its files by, and what it has read of each: the team's rules, the style checks
/// that are on for some files, each file as walked and the style findings made while its tree was at hand. It serves one
/// analysis and is filled from one thread.
/// </summary>
internal sealed class FolderChecks
{
    private readonly IReadOnlyDictionary<string, StyleOption> _options;
    private readonly string _repositoryRoot;
    private readonly Dictionary<string, WalkedFile> _walked = new Dictionary<string, WalkedFile>(FilePaths.Comparer());
    private readonly Dictionary<string, IReadOnlyList<Finding>> _styles = new Dictionary<string, IReadOnlyList<Finding>>(FilePaths.Comparer());

    /// <summary>
    /// The team's rules alone.
    /// </summary>
    /// <param name="rules">The rules to judge.</param>
    public FolderChecks(IReadOnlyList<RuleDefinition> rules)
        : this(rules, null, null)
    {
    }

    /// <summary>
    /// The team's rules and the style checks.
    /// </summary>
    /// <param name="rules">The rules to judge.</param>
    /// <param name="options">The check of each file that has one on, by its full path, looked up as the file system compares paths; read, never changed. Null for none.</param>
    /// <param name="repositoryRoot">The repository's full path, which a style finding's rule is told relative to; null with no options.</param>
    public FolderChecks(IReadOnlyList<RuleDefinition> rules, IReadOnlyDictionary<string, StyleOption> options, string repositoryRoot)
    {
        ArgumentNullException.ThrowIfNull(rules);

        Rules = rules;
        _options = options;
        _repositoryRoot = repositoryRoot;
    }

    /// <summary>The team's rules.</summary>
    public IReadOnlyList<RuleDefinition> Rules { get; }

    /// <summary>
    /// Takes a walked file while the analysis that walked it is open: a file with a style check on is checked on the same
    /// tree, which is not kept.
    /// </summary>
    /// <param name="analysis">The analysis the file was walked in.</param>
    /// <param name="file">The full path of the file.</param>
    /// <param name="walked">What the walk made of it.</param>
    public void Take(ProjectAnalysis analysis, string file, WalkedFile walked)
    {
        _walked.Add(file, walked);

        if(_options == null || !_options.TryGetValue(file, out var option))
            return;

        _styles.Add(file, StyleFindings.ForFile(analysis.TreeOf(file), file, _repositoryRoot, option));
    }

    /// <summary>What the walk made of a file that was taken.</summary>
    /// <param name="file">The full path of the file.</param>
    /// <returns>The walked file.</returns>
    public WalkedFile WalkedOf(string file)
    {
        return _walked[file];
    }

    /// <summary>The style findings of a file that was taken.</summary>
    /// <param name="file">The full path of the file.</param>
    /// <returns>The findings; empty for a file with no check on.</returns>
    public IReadOnlyList<Finding> StyleFindingsOf(string file)
    {
        if(_styles.TryGetValue(file, out var findings))
            return findings;

        return Array.Empty<Finding>();
    }
}