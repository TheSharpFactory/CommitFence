using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.Core.Review;

/// <summary>
/// What judging one file with the analysis of its language needs: the file, its text and the rules that apply to it.
/// </summary>
internal sealed class CodeAnalysisRequest
{
    public FileToReview File { get; init; }

    public CodeFile Code { get; init; }

    public ICodeAnalysis Analysis { get; init; }

    public IReadOnlyList<RuleDefinition> Rules { get; init; }

    /// <summary>The full path of the folder that holds the file's project file; null when there is none, and for a file judged from the text git holds.</summary>
    public string ProjectFolder { get; init; }
}