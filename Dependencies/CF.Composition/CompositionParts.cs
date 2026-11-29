using CF.Core.Ports;
using CF.Core.Services;

namespace CF.Composition;

/// <summary>
/// The adapters and services that more than one part of the review is built from, handed from one creation method to
/// the next. Every value is always set.
/// </summary>
internal sealed class CompositionParts
{
    public IFileSystem FileSystem { get; init; }

    public IClock Clock { get; init; }

    public IProcessRunner ProcessRunner { get; init; }

    public IDataFolder DataFolder { get; init; }

    public IGit Git { get; init; }

    public IProductInfoService ProductInfo { get; init; }
}