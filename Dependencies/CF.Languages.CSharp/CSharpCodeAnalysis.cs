using System;
using System.Collections.Generic;
using CF.Analysis;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Style;
using CF.Core.Findings;
using CF.Core.Fixes;
using CF.Core.Rules;
using CF.Languages.CSharp.Catalog.Types;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Languages.CSharp;

/// <summary>
/// Judges C# code against the rules with the analysis library: it reads the code with no build and writes nothing.
/// </summary>
public sealed class CSharpCodeAnalysis : ICodeAnalysis, IEditorConfigAnalysis
{
    private static string CompilerWarningsReason { get; } = "the rule judges the compiler's warnings, which CommitFence does not report";

    private static string ProjectFilesReason { get; } = "the rule is for a project or a solution file, and this is C# code";

    private static string ConstantReason { get; } = "the rule judges whether a const field is needed as a constant, which depends on the other files of the project and not on this code alone";

    /// <inheritdoc />
    public string LanguageId
    {
        get { return "csharp"; }
    }

    /// <inheritdoc />
    /// <remarks>
    /// The case of the ending does not matter: Windows paths may spell it in either case.
    /// </remarks>
    public bool JudgesFile(string path)
    {
        return path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public string WhyNotJudgedAlone(RuleDefinition rule)
    {
        if(string.CompareOrdinal(rule.ArtifactType, CompilerWarningType.Name) == 0)
            return CompilerWarningsReason;

        if(string.CompareOrdinal(rule.ArtifactType, ProjectType.Name) == 0 || string.CompareOrdinal(rule.ArtifactType, SolutionType.Name) == 0)
            return ProjectFilesReason;

        if(AsksIfNeededAsConstant(rule.Where) || AsksIfNeededAsConstant(rule.Require))
            return ConstantReason;

        return null;
    }

    /// <inheritdoc />
    /// <remarks>
    /// A plain scan for a line that starts with an <c>#if</c> or <c>#elif</c> directive, after spaces, is the cheap first
    /// step: a text with no such line is not parsed. Only when a line does start so is the text parsed, because the line may
    /// be inside a raw string literal, a verbatim string or a comment, where it is no directive.
    /// </remarks>
    public bool HasCodeSwitchedBySymbols(string code)
    {
        return HasLineStartingConditionalSection(code) && HasConditionalDirective(code);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Directory.Build.props, the project files and Directory.Build.targets are read, with the SDK's own list of the installed
    /// .NET; nothing is built and no <c>Import</c> is followed.
    /// </remarks>
    public ProjectContext ReadProject(string folder, IReadOnlyList<ProjectFileText> files)
    {
        return CodeAnalyzer.ReadProject(folder, files);
    }

    /// <inheritdoc />
    public FolderAnalysis AnalyzeFolder(string folder, ProjectContext project, IReadOnlyList<ProjectFileText> above, IReadOnlyList<RuleDefinition> rules)
    {
        try
        {
            return CodeAnalyzer.AnalyzeFolder(folder, project, above, rules);
        }
        catch(SdkNotFoundException exception)
        {
            throw new AnalysisNotReadyException(exception.Message);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<Finding> AnalyzeFile(string file, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
    {
        try
        {
            return CodeAnalyzer.AnalyzeFile(file, project, rules);
        }
        catch(SdkNotFoundException exception)
        {
            throw new AnalysisNotReadyException(exception.Message);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<Finding> AnalyzeFile(string file, string text, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
    {
        try
        {
            return CodeAnalyzer.AnalyzeFile(file, text, project, rules);
        }
        catch(SdkNotFoundException exception)
        {
            throw new AnalysisNotReadyException(exception.Message);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<Finding> AnalyzeFragment(string code, ProjectContext project, IReadOnlyList<RuleDefinition> rules)
    {
        try
        {
            return CodeAnalyzer.AnalyzeFragment(code, project, rules);
        }
        catch(SdkNotFoundException exception)
        {
            throw new AnalysisNotReadyException(exception.Message);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<ArtifactVerdict> JudgeFragment(string code, RuleDefinition rule)
    {
        try
        {
            return CodeAnalyzer.JudgeFragment(code, rule);
        }
        catch(SdkNotFoundException exception)
        {
            throw new AnalysisNotReadyException(exception.Message);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<ArtifactVerdict> JudgeFile(string file, ProjectContext project, RuleDefinition rule)
    {
        try
        {
            return CodeAnalyzer.JudgeFile(file, project, rule);
        }
        catch(SdkNotFoundException exception)
        {
            throw new AnalysisNotReadyException(exception.Message);
        }
    }

    /// <inheritdoc />
    public bool IsEditorConfigRoot(string text)
    {
        return EditorConfigStyle.IsRoot(text);
    }

    /// <inheritdoc />
    public IEditorConfigReview CreateEditorConfigReview(string repositoryFolder)
    {
        return new CSharpEditorConfigReview(repositoryFolder);
    }

    /// <inheritdoc />
    public bool CanFix(RuleDefinition rule)
    {
        return CodeAnalyzer.CanFix(rule);
    }

    /// <inheritdoc />
    public FixedCode FixFile(CodeToFix code, RuleDefinition rule)
    {
        try
        {
            return CodeAnalyzer.FixFile(code, rule);
        }
        catch(SdkNotFoundException exception)
        {
            throw new AnalysisNotReadyException(exception.Message);
        }
    }

    private static bool HasLineStartingConditionalSection(string code)
    {
        var rest = code.AsSpan();

        while(rest.Length > 0)
        {
            var end = rest.IndexOf('\n');
            var line = end >= 0 ? rest.Slice(0, end) : rest;

            rest = end >= 0 ? rest.Slice(end + 1) : ReadOnlySpan<char>.Empty;

            if(StartsConditionalSection(line))
                return true;
        }

        return false;
    }

    private static bool StartsConditionalSection(ReadOnlySpan<char> line)
    {
        var directive = line.TrimStart();

        if(directive.Length == 0 || directive[0] != '#')
            return false;

        var name = directive.Slice(1).TrimStart();

        return name.StartsWith("if", StringComparison.Ordinal) || name.StartsWith("elif", StringComparison.Ordinal);
    }

    private static bool HasConditionalDirective(string code)
    {
        var tree = CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.Latest));

        foreach(var trivia in tree.GetRoot().DescendantTrivia())
        {
            if(trivia.IsKind(SyntaxKind.IfDirectiveTrivia) || trivia.IsKind(SyntaxKind.ElifDirectiveTrivia))
                return true;
        }

        return false;
    }

    private static bool AsksIfNeededAsConstant(IReadOnlyList<RuleCondition> conditions)
    {
        foreach(var condition in conditions)
        {
            if(string.CompareOrdinal(condition.PropertyName, FieldType.NeededAsConstant) == 0)
                return true;
        }

        return false;
    }
}