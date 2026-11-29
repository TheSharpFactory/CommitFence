using CF.Core.Code;

namespace CF.Core.Services;

/// <summary>A committed path and the language that can read exemptions from it.</summary>
internal sealed class OwnedExemptionFile
{
    public OwnedExemptionFile(string path, ILanguage language)
    {
        Path = path;
        Language = language;
    }

    public string Path { get; }

    public ILanguage Language { get; }
}