namespace CF.Tests.CodeGeneration;

/// <summary>
/// The name of the xunit collection that keeps the tests of the C# writer one after the other: the writer is one static
/// buffer, so two test classes must never write at the same time.
/// </summary>
public static class CodeGenerationCollection
{
    /// <summary>
    /// The collection name; a constant because an attribute argument has to be one.
    /// </summary>
    public const string Name = "CSharpFile writer";
}