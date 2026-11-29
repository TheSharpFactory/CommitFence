using System.Collections.Generic;

namespace CF.Core.Code;

/// <summary>
/// What a language's build said about one tree: what every declaration is and what every name refers to, for the parts
/// of the build that answered completely, and a plain sentence for each part that did not.
/// </summary>
/// <remarks>
/// Only an answer without gaps may be judged; a gap means the rules that need meaning are not run.
/// </remarks>
public sealed class MeaningAnswers
{
    /// <summary>
    /// The identifier of the language, such as csharp.
    /// </summary>
    public string Language { get; init; }

    /// <summary>
    /// What the declarations are.
    /// </summary>
    public IReadOnlyList<MeaningDeclaration> Declarations { get; init; }

    /// <summary>
    /// What the names refer to.
    /// </summary>
    public IReadOnlyList<MeaningUse> Uses { get; init; }

    /// <summary>
    /// The keys of the parts of the build that answered.
    /// </summary>
    public IReadOnlyList<string> Parts { get; init; }

    /// <summary>
    /// A sentence for each part that should have answered and did not, or for the whole when nothing could be asked.
    /// </summary>
    public IReadOnlyList<string> Gaps { get; init; }

    /// <summary>
    /// A short entry for each part whose build fails, such as "Bad (net11.0): 1 compile error".
    /// </summary>
    /// <remarks>
    /// Each of them is also a gap. A gap of another kind, such as a missing SDK or a project that cannot be loaded, is
    /// not a failed build: the code may be fine, and fixing the build would not help.
    /// </remarks>
    public IReadOnlyList<string> FailedBuilds { get; init; }

    /// <summary>
    /// The assemblies built from the source of the tree.
    /// </summary>
    /// <remarks>
    /// A used type of one of them, whose file is not known, is declared in code this review did not compile; a used
    /// type of any other assembly comes from a library. Empty when the answers are for the tree before a push, which is
    /// never asked where a type lives.
    /// </remarks>
    public IReadOnlyList<string> TreeAssemblies { get; init; }

    /// <summary>
    /// Whether every part answered.
    /// </summary>
    public bool IsComplete
    {
        get { return Gaps.Count == 0; }
    }

    /// <summary>
    /// Answers that hold nothing and say why.
    /// </summary>
    /// <param name="language">The language the answers are for.</param>
    /// <param name="reason">Why there are no answers.</param>
    /// <returns>Empty answers with the reason.</returns>
    public static MeaningAnswers Missing(string language, string reason)
    {
        return new MeaningAnswers
        {
            Language = language,
            Declarations = new List<MeaningDeclaration>(),
            Uses = new List<MeaningUse>(),
            Parts = new List<string>(),
            Gaps = new List<string> { reason },
            FailedBuilds = new List<string>(),
            TreeAssemblies = new List<string>()
        };
    }
}