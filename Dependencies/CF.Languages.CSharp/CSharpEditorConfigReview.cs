using System;
using System.Collections.Generic;
using System.IO;
using CF.Analysis;
using CF.Analysis.Style;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;

namespace CF.Languages.CSharp;

/// <summary>
/// The style checks of one review of C# files. Each chain of .editorconfig files is parsed once, and each source file
/// keeps what its own chain says of it.
/// </summary>
internal sealed class CSharpEditorConfigReview : IEditorConfigReview
{
    private static string ScriptNote { get; } = "IDE2000 not checked: the text git holds does not parse as a whole C# file";

    private readonly string _root;

    // by the list itself: the files of one chain come as one list
    private readonly Dictionary<IReadOnlyList<ProjectFileText>, EditorConfigStyle> _styles =
        new Dictionary<IReadOnlyList<ProjectFileText>, EditorConfigStyle>(ReferenceEqualityComparer.Instance);

    // holds a source file only when a check is on for it; on Windows the folder may spell a path in another case
    private readonly Dictionary<string, StyleOption> _options = new Dictionary<string, StyleOption>(FilePaths.Comparer());

    public CSharpEditorConfigReview(string repositoryFolder)
    {
        ArgumentNullException.ThrowIfNull(repositoryFolder);

        _root = Path.GetFullPath(repositoryFolder);
    }

    public void Prepare(string absoluteSourcePath, IReadOnlyList<ProjectFileText> configs)
    {
        ArgumentNullException.ThrowIfNull(absoluteSourcePath);
        ArgumentNullException.ThrowIfNull(configs);

        var path = Path.GetFullPath(absoluteSourcePath);

        _options.Remove(path);

        if(configs.Count == 0)
            return;

        var option = OptionFor(path, configs);

        if(option != null)
            _options.Add(path, option);
    }

    public IReadOnlyList<Finding> AnalyzeFile(FileToReview file, ProjectContext project, IReadOnlyList<RuleDefinition> rules, out string styleNote)
    {
        ArgumentNullException.ThrowIfNull(file);

        styleNote = null;

        var findings = AnalyzeByRules(file, project, rules, out var tree);
        var path = Path.GetFullPath(file.ReadPath);

        if(!_options.TryGetValue(path, out var option))
            return findings;

        // only the text git holds is ever read as a script
        if(tree.Options.Kind == SourceCodeKind.Script)
        {
            styleNote = ScriptNote;

            return findings;
        }

        var all = new List<Finding>(findings);

        all.AddRange(StyleFindings.ForFile(tree, path, _root, option));

        return all;
    }

    public FolderAnalysis AnalyzeFolder(string folder, ProjectContext project, IReadOnlyList<ProjectFileText> above, IReadOnlyList<RuleDefinition> rules)
    {
        try
        {
            return CodeAnalyzer.AnalyzeReviewedFolder(folder, project, above, new FolderChecks(rules, _options, _root));
        }
        catch(SdkNotFoundException exception)
        {
            throw new AnalysisNotReadyException(exception.Message);
        }
    }

    private static IReadOnlyList<Finding> AnalyzeByRules(FileToReview file, ProjectContext project, IReadOnlyList<RuleDefinition> rules, out SyntaxTree tree)
    {
        try
        {
            return CodeAnalyzer.AnalyzeSource(file, project, rules, out tree);
        }
        catch(SdkNotFoundException exception)
        {
            throw new AnalysisNotReadyException(exception.Message);
        }
    }

    private StyleOption OptionFor(string path, IReadOnlyList<ProjectFileText> configs)
    {
        if(!_styles.TryGetValue(configs, out var style))
        {
            style = new EditorConfigStyle(configs);
            _styles.Add(configs, style);
        }

        try
        {
            return style.MultipleBlankLinesFor(path);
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