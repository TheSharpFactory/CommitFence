namespace CF.Core.Services;

/// <summary>The result of trying to create the initial settings file.</summary>
internal sealed class StarterSettingsWrite
{
    public StarterSettingsWrite(string message, bool created)
    {
        Message = message;
        Created = created;
    }

    public string Message { get; }

    public bool Created { get; }
}