using System;
using System.Collections.Generic;
using CF.Analysis.Style;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.Analysis;

/// <summary>
/// What one analysis of a folder judges its files by, and what it has read of each: the team's rules, the style checks
/// that are on for some files, each file as walked and the style findings made while its model was at hand. It serves one
/// analysis and is filled from one thread, never while files are walked.
/// </summary>
internal sealed class FolderChecks
{
    private readonly IReadOnlyDictionary<string, StyleOptions> _options;
    private readonly StyleFindings _findings;
    private readonly Dictionary<string, WalkedFile> _walked = new Dictionary<string, WalkedFile>(FilePaths.Comparer());
    private readonly Dictionary<string, ProjectContext> _projects = new Dictionary<string, ProjectContext>(FilePaths.Comparer());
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
    /// <param name="options">The checks of each file that has one on, by its full path, looked up as the file system compares paths; read, never changed. Null for none.</param>
    /// <param name="findings">What reports the breaches of those checks; null with no options.</param>
    public FolderChecks(IReadOnlyList<RuleDefinition> rules, IReadOnlyDictionary<string, StyleOptions> options, StyleFindings findings)
    {
        ArgumentNullException.ThrowIfNull(rules);

        RuleJudge = new RuleJudge(rules);
        _options = options;
        _findings = findings;
    }

    /// <summary>What judges each file by the team's rules, the one judge of the whole folder; files may be judged at the same time.</summary>
    public RuleJudge RuleJudge { get; }

    /// <summary>
    /// Whether a body in one of the files taken was left alone only because the file's model could not prove that the change
    /// keeps its meaning.
    /// </summary>
    public bool MissingBinding { get; private set; }

    /// <summary>
    /// Whether a variable in one of the files taken was left alone only because the file's model could not tell if the
    /// change keeps its type.
    /// </summary>
    public bool MissingVariableBinding { get; private set; }

    /// <summary>
    /// Whether a name in one of the files taken was left alone only because the file's model could not tell if an interface
    /// or a base class decides it.
    /// </summary>
    public bool MissingNamingBinding { get; private set; }

    /// <summary>
    /// Takes the project of a file before the file is walked. Files of several projects can share a compilation, so each
    /// keeps its own; it is kept only for a file with a check that depends on the project's C# version.
    /// </summary>
    /// <param name="file">The full path of the file.</param>
    /// <param name="project">The file's own project.</param>
    public void TakeProject(string file, ProjectContext project)
    {
        if(_options == null || !_options.TryGetValue(file, out var options))
            return;

        if(options.NamespaceDeclaration != null || options.Bodies.NeedsLanguageVersion)
            _projects.Add(file, project);
    }

    /// <summary>
    /// What the style checks are asked of a file, for its walk to fill in. Files may be asked about at the same time.
    /// </summary>
    /// <param name="file">The full path of the file.</param>
    /// <returns>A new review; null for a file with no check on.</returns>
    public StyleFileReview StyleReviewOf(string file)
    {
        if(_options == null || !_options.TryGetValue(file, out var options))
            return null;

        _projects.TryGetValue(file, out var project);

        return new StyleFileReview { Path = file, Project = project, Options = options, Reporter = _findings };
    }

    /// <summary>
    /// Takes a file once it and every file walked beside it are done.
    /// </summary>
    /// <param name="file">The full path of the file.</param>
    /// <param name="walked">What the walk made of it.</param>
    /// <param name="review">Its style review, filled in; null for a file with no check on.</param>
    public void Take(string file, WalkedFile walked, StyleFileReview review)
    {
        _walked.Add(file, walked);

        if(review == null)
            return;

        _styles.Add(file, review.Findings);

        if(review.MissingBinding)
            MissingBinding = true;

        if(review.MissingVariableBinding)
            MissingVariableBinding = true;

        if(review.MissingNamingBinding)
            MissingNamingBinding = true;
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