using CF.CodeGeneration;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// A declaration read into an object of the artifact model, or the reason it cannot be.
/// </summary>
internal sealed class DeclarationRead
{
    private DeclarationRead(DeclarationBase model, string reason)
    {
        Model = model;
        Reason = reason;
    }

    /// <summary>The declaration as an object of the model; nothing when there is a reason.</summary>
    public DeclarationBase Model { get; }

    /// <summary>Why the declaration cannot be read into the model, in plain words; nothing when it was read.</summary>
    public string Reason { get; }

    /// <summary>The declaration was read into this object.</summary>
    public static DeclarationRead Of(DeclarationBase model)
    {
        return new DeclarationRead(model, null);
    }

    /// <summary>The declaration has something the model has no member for, or the reason it cannot be read.</summary>
    public static DeclarationRead Refused(string reason)
    {
        return new DeclarationRead(null, reason);
    }
}