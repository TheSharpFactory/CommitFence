namespace CF.Languages.CSharp.Meaning;

/// <summary>What the compiler says of one occurrence of a use: whether it is a call, and how.</summary>
internal sealed class UseDetail
{
    /// <summary>A reference to a type or a member.</summary>
    public static UseDetail Reference { get; } = new UseDetail(false, string.Empty, string.Empty);

    /// <summary>Creates the detail of an occurrence.</summary>
    public UseDetail(bool isCall, string typeArguments, string passedParameterTypes)
    {
        IsCall = isCall;
        TypeArguments = typeArguments;
        PassedParameterTypes = passedParameterTypes;
    }

    /// <summary>Whether the occurrence is an invocation or an object creation.</summary>
    public bool IsCall { get; }

    /// <summary>The type arguments of the constructed type or generic method that is called, full names joined by a comma and a space.</summary>
    public string TypeArguments { get; }

    /// <summary>The parameter types that receive an argument the code wrote, in parameter order, joined by a comma and a space.</summary>
    public string PassedParameterTypes { get; }
}