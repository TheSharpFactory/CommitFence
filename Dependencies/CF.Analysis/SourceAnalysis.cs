using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CF.Analysis.Style;
using CF.Core.Findings;
using CF.Core.Review;
using CF.Core.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis;

/// <summary>
/// Judges the source files of one review, one at a time. The first named file of a project is read with a workspace of its
/// own; the later ones reuse the references and the global usings of its compilation, and never see another file.
/// </summary>
internal sealed class SourceAnalysis
{
    // the compilation of a project with its global usings and no file of the person's: nothing of a workspace is kept
    private readonly Dictionary<ProjectContext, Compilation> _templates = new Dictionary<ProjectContext, Compilation>(ReferenceEqualityComparer.Instance);

    // one file under review, from the text it holds or from disk; its style checks, null for none, are made on the
    // model the walk read, and what they find goes into the review given
    public IReadOnlyList<Finding> AnalyzeSource(FileToReview file, ProjectContext project, IReadOnlyList<RuleDefinition> rules, StyleFileReview review)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(rules);

        var walked = CodeAnalyzer.WalkSource(file, project, review, this);

        return new RuleJudge(rules).Judge(walked);
    }

    /// <summary>
    /// Walks a named file as a compilation of that file alone, with the global usings of its project. The text is the one the
    /// review read: the file is not opened, and need not be there any more.
    /// </summary>
    /// <param name="file">The file, with its text.</param>
    /// <param name="project">The project of the file, which has a folder.</param>
    /// <param name="review">The style checks of the file; null for none.</param>
    /// <returns>The walked file.</returns>
    public WalkedFile WalkNamedFile(FileToReview file, ProjectContext project, StyleFileReview review)
    {
        var path = Path.GetFullPath(file.ReadPath);
        var text = file.TextFromWorkingFolder;

        if(_templates.TryGetValue(project, out var template))
            return CodeAnalyzer.WalkModel(ModelOf(path, text, template), path, project.Folder, review);

        using(var analysis = new ProjectAnalysis(CodeAnalyzer.CapturedSource(path, text, project)))
        {
            var model = analysis.ModelOf(path);
            var walked = CodeAnalyzer.WalkModel(model, path, project.Folder, review);

            // a file that could not be walked leaves no template
            _templates.Add(project, model.Compilation.RemoveSyntaxTrees(model.SyntaxTree));

            return walked;
        }
    }

    // the file comes before the global usings, as in the compilation of a workspace
    private static SemanticModel ModelOf(string path, string text, Compilation template)
    {
        var source = CSharpSyntaxTree.ParseText(SourceText.From(text, Encoding.UTF8), ProjectAnalysis.ParseOptionsOf(CodeAnalyzer.Symbols), path);
        var trees = new List<SyntaxTree> { source };

        trees.AddRange(template.SyntaxTrees);

        return template.RemoveAllSyntaxTrees().AddSyntaxTrees(trees).GetSemanticModel(source);
    }
}