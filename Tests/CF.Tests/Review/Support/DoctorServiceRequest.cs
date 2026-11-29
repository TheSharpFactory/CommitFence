using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// The ports and runners used to assemble a <see cref="Core.Services.DoctorService"/> in <see cref="DoctorTests"/>.
/// </summary>
internal sealed class DoctorServiceRequest
{
    public string Folder { get; init; }

    public IDoctorGit Git { get; init; }

    public IDataFolder DataFolder { get; init; }

    public IProcessRunner GitRunner { get; init; }

    public IProcessRunner Dotnet { get; init; }
}