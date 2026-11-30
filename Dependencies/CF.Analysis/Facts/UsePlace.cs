namespace CF.Analysis.Facts;

/// <summary>
/// What is known of one occurrence of a use: the simple name written there, and whether and how it is a call.
/// </summary>
/// <remarks>
/// A call is an invocation or an object creation. For a call, the type arguments are those of the constructed type that
/// is created or of the generic method that is called, and the parameter types are those that receive an argument the
/// code wrote. A reference to a type or a member is not a call, and has neither.
/// </remarks>
internal sealed class UsePlace
{
    private UsePlace(string writtenName, bool isCall, string typeArguments, string passedParameterTypes)
    {
        WrittenName = writtenName;
        IsCall = isCall;
        TypeArguments = typeArguments;
        PassedParameterTypes = passedParameterTypes;
    }

    /// <summary>A use that is a reference, with no simple name of its own.</summary>
    public static UsePlace Reference { get; } = new UsePlace(string.Empty, false, string.Empty, string.Empty);

    public string WrittenName { get; }

    public bool IsCall { get; }

    public string TypeArguments { get; }

    public string PassedParameterTypes { get; }

    /// <summary>A reference by a simple name written in the source.</summary>
    public static UsePlace Written(string name)
    {
        return new UsePlace(name, false, string.Empty, string.Empty);
    }

    /// <summary>A call.</summary>
    public static UsePlace Call(string typeArguments, string passedParameterTypes)
    {
        return new UsePlace(string.Empty, true, typeArguments, passedParameterTypes);
    }

    /// <summary>
    /// What is known of the occurrence when syntax and operations both found it: the written name of either, and the
    /// call of either.
    /// </summary>
    public UsePlace Join(UsePlace other)
    {
        var name = WrittenName.Length > 0 ? WrittenName : other.WrittenName;
        var call = IsCall ? this : other;

        return new UsePlace(name, IsCall || other.IsCall, call.TypeArguments, call.PassedParameterTypes);
    }
}