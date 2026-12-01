namespace CF.CodeGeneration;

/// <summary>
/// The C# keyword written for each access modifier.
/// </summary>
internal static class AccessModifierConstants
{
    /// <summary>
    /// The type or member can be accessed by any other code in the same assembly or another assembly that references it.
    /// </summary>
    public static string Public { get; } = "public";

    /// <summary>
    /// The type or member can be accessed only by code in the same class or struct.
    /// </summary>
    public static string Private { get; } = "private";

    /// <summary>
    /// The type or member can be accessed only by code in the same class, or in a class that is derived from that class.
    /// </summary>
    public static string Protected { get; } = "protected";

    /// <summary>
    /// The type or member can be accessed by any code in the same assembly, but not from another assembly.
    /// </summary>
    public static string Internal { get; } = "internal";

    /// <summary>
    /// The type or member can be accessed by any code in the assembly in which it is declared, or from within a derived class in another assembly.
    /// </summary>
    public static string ProtectedInternal { get; } = "protected internal";

    /// <summary>
    /// The type or member can be accessed only within its declaring assembly, by code in the same class or in a type that is derived from that class.
    /// </summary>
    public static string PrivateProtected { get; } = "private protected";

    /// <summary>
    /// Used in interfaces.  No Access Modifier.
    /// </summary>
    public static string None { get; } = "";
}