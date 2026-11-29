using CF.Core.Code;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// The C# plug-in with a source of meaning that the test controls.
/// </summary>
internal sealed class FixedMeaningLanguage : ILanguage
{
    private readonly ILanguage _inner;

    public FixedMeaningLanguage(ILanguage inner, IMeaningSource meaning)
    {
        _inner = inner;
        Meaning = meaning;
    }

    public string Id
    {
        get { return _inner.Id; }
    }

    public string Name
    {
        get { return _inner.Name; }
    }

    public IArtifactCatalog Catalog
    {
        get { return _inner.Catalog; }
    }

    public ICodeReader Reader
    {
        get { return _inner.Reader; }
    }

    public IToolchain Toolchain
    {
        get { return null; }
    }

    public IMeaningSource Meaning { get; }

    public IRepositoryRules RepositoryRules
    {
        get { return null; }
    }

    public bool OwnsFile(string path)
    {
        return _inner.OwnsFile(path);
    }
}