using CF.Core.Code;

namespace CF.Tests.Toolchain.Support;

/// <summary>
/// The C# plug-in with a toolchain that throws when it runs.
/// </summary>
internal sealed class ThrowingLanguage : ILanguage
{
    private readonly ILanguage _inner;

    public ThrowingLanguage(ILanguage inner)
    {
        _inner = inner;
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

    public IToolchain Toolchain { get; } = new ThrowingToolchain();

    public IMeaningSource Meaning
    {
        get { return null; }
    }

    public IRepositoryRules RepositoryRules
    {
        get { return null; }
    }

    public bool OwnsFile(string path)
    {
        return _inner.OwnsFile(path);
    }
}