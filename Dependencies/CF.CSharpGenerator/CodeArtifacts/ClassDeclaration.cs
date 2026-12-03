namespace CF.CodeGeneration;

/// <summary>
/// A class to write: its modifiers, name, type parameters, base class, interfaces, attributes and summary.
/// </summary>
public sealed class ClassDeclaration : PolymorphicDeclarationBase
{
    /// <summary>
    /// The kind of declaration, always Class.
    /// </summary>
    public override ArtifactKind Artifact
    {
        get
        {
            return ArtifactKind.Class;
        }
    }

    /// <summary>
    /// The class this class derives from, as written in the base list; null or blank when it has none.
    /// </summary>
    public string BaseClass { get; set; }

    /// <summary>
    /// True when BaseClass has text.
    /// </summary>
    public bool IsDerived { get { return !string.IsNullOrWhiteSpace(BaseClass); } }

    /// <summary>
    /// The type this class declares: its name followed by its type parameters in angle brackets, made on the first read
    /// and kept.
    /// </summary>
    public new TypeInfo ReturnType
    {
        get
        {
            if(field == null)
            {
                var type = Name;

                if(IsGeneric)
                {
                    type += "<";
                    type += GenericParams.ToString();
                    type += ">";
                }

                field = new TypeInfo(type);
            }

            return field;
        }
    }
}