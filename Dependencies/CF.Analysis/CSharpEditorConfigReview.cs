using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis.Style;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;

namespace CF.Analysis;

/// <summary>
/// The style checks of one review of C# files. Each chain of .editorconfig files is parsed once, and each source file
/// keeps what its own chain says of it.
/// </summary>
internal sealed class CSharpEditorConfigReview : IEditorConfigReview
{
    private static string ScriptReason { get; } = " not checked: the text git holds does not parse as a whole C# file";

    private static string MissingBindingNote { get; } =
        "Some lambdas were left out of the check of their body style (IDE0053), because the code read for this review does not show whether the change would keep their meaning.";

    private static string MissingVariableBindingNote { get; } =
        "Some variable types were left out of the style checks (IDE0007, IDE0008) because the code read for this review does not show whether changing the declaration would preserve its type.";

    private static string MissingNamingBindingNote { get; } =
        "Some names were left out of the check of the naming rules (IDE1006), because the code read for this review does not show whether an interface or a base class decides them.";

    private readonly string _root;
    private readonly StyleFindings _findings;

    // of this review alone, whether or not a style check is on
    private readonly SourceAnalysis _analysis = new SourceAnalysis();

    // by the list itself: the files of one chain come as one list
    private readonly Dictionary<IReadOnlyList<ProjectFileText>, EditorConfigStyle> _styles =
        new Dictionary<IReadOnlyList<ProjectFileText>, EditorConfigStyle>(ReferenceEqualityComparer.Instance);

    // holds a source file only when a check is on for it; on Windows the folder may spell a path in another case
    private readonly Dictionary<string, StyleOptions> _options = new Dictionary<string, StyleOptions>(FilePaths.Comparer());

    private readonly List<string> _notes = new List<string>();

    public CSharpEditorConfigReview(string repositoryFolder)
    {
        ArgumentNullException.ThrowIfNull(repositoryFolder);

        _root = Path.GetFullPath(repositoryFolder);
        _findings = new StyleFindings(_root);
    }

    /// <summary>
    /// What the style checks could not tell in the files analyzed so far, each a whole sentence that names no file and is
    /// said once however many files it is true of.
    /// </summary>
    public IReadOnlyList<string> Notes
    {
        get { return _notes; }
    }

    public void Prepare(string absoluteSourcePath, IReadOnlyList<ProjectFileText> configs)
    {
        ArgumentNullException.ThrowIfNull(absoluteSourcePath);
        ArgumentNullException.ThrowIfNull(configs);

        var path = Path.GetFullPath(absoluteSourcePath);

        _options.Remove(path);

        if(configs.Count == 0)
            return;

        var options = OptionsFor(path, configs);

        if(!options.AreAllOff)
            _options.Add(path, options);
    }

    public IReadOnlyList<Finding> AnalyzeFile(FileToReview file, ProjectContext project, IReadOnlyList<RuleDefinition> rules, out string styleNote)
    {
        ArgumentNullException.ThrowIfNull(file);

        styleNote = null;

        var review = StyleReviewOf(file, project);
        var findings = AnalyzeByRules(file, project, rules, review);

        if(review == null)
            return findings;

        if(review.IsScript)
        {
            styleNote = IdsOf(review.Options) + ScriptReason;

            return findings;
        }

        if(review.MissingBinding)
            NoteOnce(MissingBindingNote);

        if(review.MissingVariableBinding)
            NoteOnce(MissingVariableBindingNote);

        if(review.MissingNamingBinding)
            NoteOnce(MissingNamingBindingNote);

        var all = new List<Finding>(findings);

        all.AddRange(review.Findings);

        return all;
    }

    public FolderAnalysis AnalyzeFolder(string folder, ProjectContext project, IReadOnlyList<ProjectFileText> above, IReadOnlyList<RuleDefinition> rules)
    {
        try
        {
            var checks = new FolderChecks(rules, _options, _findings);
            var analysis = CodeAnalyzer.AnalyzeReviewedFolder(folder, project, above, checks);

            if(checks.MissingBinding)
                NoteOnce(MissingBindingNote);

            if(checks.MissingVariableBinding)
                NoteOnce(MissingVariableBindingNote);

            if(checks.MissingNamingBinding)
                NoteOnce(MissingNamingBindingNote);

            return analysis;
        }
        catch(SdkNotFoundException exception)
        {
            throw new AnalysisNotReadyException(exception.Message);
        }
    }

    // null when no check is on for the file
    private StyleFileReview StyleReviewOf(FileToReview file, ProjectContext project)
    {
        var path = Path.GetFullPath(file.ReadPath);

        if(!_options.TryGetValue(path, out var options))
            return null;

        return new StyleFileReview { Path = path, Project = project, Options = options, Reporter = _findings };
    }

    private void NoteOnce(string note)
    {
        if(!_notes.Contains(note))
            _notes.Add(note);
    }

    private static string IdsOf(StyleOptions options)
    {
        var ids = new List<string>();
        var bodies = options.Bodies;
        var variables = options.Variables;
        var checks = new StyleOption[]
        {
            options.MultipleBlankLines, options.NamespaceDeclaration, options.UsingPlacement, options.ModifierOrder,
            bodies.Constructors, bodies.Methods, bodies.Conversions, bodies.Operators, bodies.Properties, bodies.Indexers,
            bodies.Accessors, bodies.Lambdas, bodies.LocalFunctions,
            variables.BuiltIn, variables.Apparent, variables.Elsewhere
        };

        foreach(var option in checks)
        {
            // the three preferences for variables share two IDs
            if(option != null && !ids.Contains(option.Id))
                ids.Add(option.Id);
        }

        // one ID for all the naming rules
        if(options.Naming.Count > 0)
            ids.Add(NamingSettings.Id);

        return string.Join(", ", ids);
    }

    private IReadOnlyList<Finding> AnalyzeByRules(FileToReview file, ProjectContext project, IReadOnlyList<RuleDefinition> rules, StyleFileReview review)
    {
        try
        {
            return _analysis.AnalyzeSource(file, project, rules, review);
        }
        catch(SdkNotFoundException exception)
        {
            throw new AnalysisNotReadyException(exception.Message);
        }
    }

    private StyleOptions OptionsFor(string path, IReadOnlyList<ProjectFileText> configs)
    {
        if(!_styles.TryGetValue(configs, out var style))
        {
            style = new EditorConfigStyle(configs);
            _styles.Add(configs, style);
        }

        try
        {
            return style.ForFile(path);
        }
        catch(AnalysisNotReadyException exception)
        {
            throw new AnalysisNotReadyException(NamedInRepository(exception.Message, configs));
        }
    }

    // the message starts with the full path of the file at fault
    private string NamedInRepository(string message, IReadOnlyList<ProjectFileText> configs)
    {
        foreach(var config in configs)
        {
            if(!message.StartsWith(config.Path, StringComparison.Ordinal))
                continue;

            var relative = Path.GetRelativePath(_root, config.Path).Replace('\\', '/');

            return string.Concat(relative, message.AsSpan(config.Path.Length));
        }

        return message;
    }
}