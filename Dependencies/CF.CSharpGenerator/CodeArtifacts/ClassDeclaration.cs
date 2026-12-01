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

    private TypeInfo _returnType = null;

    /// <summary>
    /// The type this class declares: its name followed by its type parameters in angle brackets, made on the first read
    /// and kept. The setter is private and does nothing.
    /// </summary>
    public new TypeInfo ReturnType
    {
        get
        {
            if(_returnType == null)
            {
                var type = Name;

                if(IsGeneric)
                {
                    type += "<";
                    type += GenericParams.ToString();
                    type += ">";
                }

                _returnType = new TypeInfo(type);
            }

            return _returnType;
        }
        private set { }
    }
}