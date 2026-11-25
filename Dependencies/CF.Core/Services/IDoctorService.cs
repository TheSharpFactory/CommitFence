using CF.Core.Setup;

namespace CF.Core.Services;

/// <summary>The readiness diagnosis shared by both faces.</summary>
public interface IDoctorService
{
    /// <summary>Reports whether this machine can review pushes from the repository containing the folder.</summary>
    /// <param name="folder">A folder in the repository.</param>
    /// <param name="started">Receives the number of checks started, in report order, when requested.</param>
    DoctorReport Check(string folder, IProgress<int>? started = null);
}
