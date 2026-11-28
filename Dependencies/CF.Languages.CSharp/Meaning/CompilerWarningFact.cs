using CF.Core.Code;

namespace CF.Languages.CSharp.Meaning;

/// <summary>One warning the compiler gave on a source file of the tree.</summary>
internal sealed class CompilerWarningFact
{
    /// <summary>Creates a fact with a path relative to the tree, the warning's span, its id and its message.</summary>
    public CompilerWarningFact(string file, SourceSpan span, string id, string message)
    {
        File = file;
        Span = span;
        Id = id;
        Message = message;
    }

    /// <summary>The path of the source file relative to the tree.</summary>
    public string File { get; }

    /// <summary>Where the compiler placed the warning, counted from one.</summary>
    public SourceSpan Span { get; }

    /// <summary>The compiler's id, such as CS0162.</summary>
    public string Id { get; }

    /// <summary>The compiler's message.</summary>
    public string Message { get; }
}
