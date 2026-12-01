namespace CF.CodeGeneration;

/// <summary>
/// A parameter of a method or a constructor.
/// </summary>
public sealed class MethodParameter
{
    /// <summary>
    /// The name of the parameter.
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The type of the parameter as C#, with any modifier such as ref or params.
    /// </summary>
    public string ParamType { get; set; }

    /// <summary>
    /// The text of the param tag in the documentation comment. Default is empty.
    /// </summary>
    public string Description { get; set; } = "";

    /// <summary>
    /// The default value of the parameter as C#; null or blank for none.
    /// </summary>
    public string DefaultValue { get; set; }
}