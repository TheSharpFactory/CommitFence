using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CF.Core.Setup;

namespace CF.App.Tests.Support.Setup;

/// <summary>
/// A start of settings that loses a race: it is held until the test lets it go, and then a file with the given contents has
/// appeared in the folder, so that it reports that the file already exists.
/// </summary>
internal sealed class RacedSetupStart
{
    private static readonly string[] _refusal = new string[] { "Could not write commitfence.json: the file already exists." };

    private readonly TaskCompletionSource _entered;
    private readonly ManualResetEventSlim _release;
    private readonly string _contents;

    public RacedSetupStart(TaskCompletionSource entered, ManualResetEventSlim release, string contents)
    {
        _entered = entered;
        _release = release;
        _contents = contents;
    }

    /// <summary>
    /// Begins the start of settings in a folder, holds it until it is released, and writes the file that won the race.
    /// </summary>
    /// <param name="folder">The folder the settings are started in.</param>
    /// <returns>The report that the file already exists.</returns>
    public SetupReport Report(string folder)
    {
        _entered.SetResult();
        _release.Wait();
        File.WriteAllText(Path.Combine(folder, "commitfence.json"), _contents);

        return new SetupReport(_refusal, true);
    }
}