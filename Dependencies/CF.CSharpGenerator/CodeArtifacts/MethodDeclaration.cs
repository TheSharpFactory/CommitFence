#region Usings
using System.Collections.Generic;
#endregion

namespace CF.CodeGeneration;

/// <summary>
/// A method to write: its modifiers, return type, name, type parameters, parameters, attributes and summary.
/// </summary>
public sealed class MethodDeclaration : PolymorphicDeclarationBase, IMethodDeclaration
{
    /// <summary>
    /// The kind of declaration, always Method.
    /// </summary>
    public override ArtifactKind Artifact
    {
        get
        {
            return ArtifactKind.Method;
        }
    }

    /// <summary>
    /// The parameters of the method, in order; null or empty for none.
    /// </summary>
    public List<MethodParameter> Parameters { get; set; }

    /// <summary>
    /// True when the method is asynchronous: it is written with async, and a return type that is not void or Task is
    /// wrapped in Task. Default is false.
    /// </summary>
    public bool IsAsync { get; set; }

    /// <summary>
    /// An async method whose body returns the awaited call's Task instead of awaiting it: declared without the async keyword.
    /// </summary>
    public bool SkipAwait { get; set; }

    /// <summary>
    /// The call to this method, awaited when the method is asynchronous, passing a variable named after each parameter.
    /// </summary>
    /// <returns>The text 'await Name(first, second)' for an async method, 'Name(first, second)' for any other.</returns>
    public string GenerateCall()
    {
        return GenerateCall(false);
    }

    /// <summary>
    /// The call to this method; skipAwait writes it without await (the caller returns the Task).
    /// </summary>
    /// <param name="skipAwait">True to write the call without await even when the method is asynchronous.</param>
    /// <returns>The text 'await Name(first, second)', or 'Name(first, second)' when skipAwait is true or the method is not asynchronous.</returns>
    public string GenerateCall(bool skipAwait)
    {
        var parameters = "";

        if(Parameters != null && Parameters.Count > 0)
        {
            parameters = Parameters[0].Name;
            if(Parameters.Count > 1)
            {
                for(var i = 1; i < Parameters.Count; i++)
                {
                    parameters += $", {Parameters[i].Name}";
                }
            }
        }

        var awaitCall = IsAsync && !skipAwait ? "await " : "";
        return $"{awaitCall}{Name}({parameters})";
    }
}