#region Usings
using System.Collections.Generic;
#endregion

namespace CF.CodeGeneration;

/// <summary>
/// A constructor to write: its modifiers, the name of its type, its parameters and the constructor it calls.
/// </summary>
public sealed class ConstructorDeclaration : ComplexDeclarationBase
{
    /// <summary>
    /// The kind of declaration, always Constructor.
    /// </summary>
    public override ArtifactKind Artifact
    {
        get
        {
            return ArtifactKind.Constructor;
        }
    }

    /// <summary>
    /// The call that follows the colon ('base(name)' or 'this(0)'); null or blank writes none.
    /// </summary>
    public string BaseConstructor { get; set; }

    /// <summary>
    /// The parameters of the constructor, in order; null or empty for none.
    /// </summary>
    public List<MethodParameter> Parameters { get; set; }

    /// <summary>
    /// The expression that creates an object with this constructor, passing a variable named after each parameter.
    /// </summary>
    /// <returns>The text 'new Name(first, second)', or 'new Name()' when there are no parameters.</returns>
    public string GenerateCall()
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

        return $"new {Name}({parameters})";
    }
}