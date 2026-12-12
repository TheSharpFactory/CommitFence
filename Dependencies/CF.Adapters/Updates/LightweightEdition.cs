using System;

namespace CF.Adapters.Updates;

/// <summary>
/// The lightweight command line: the Linux build that uses the .NET runtime installed on the machine. Only its build
/// (-p:CommitFenceLightweight=true) writes the runtime identifier it was made for into the program's runtimeconfig, under
/// <see cref="SwitchName" />; the standalone command line and the app have no such value. A copy that has it is updated
/// from the lightweight download, never from the standalone one.
/// </summary>
internal static class LightweightEdition
{
    /// <summary>
    /// The runtimeconfig value CF.Cli.csproj writes for the lightweight build.
    /// </summary>
    public static string SwitchName { get; } = "CommitFence.LightweightRuntime";

    /// <summary>
    /// The runtime identifier the running program was built for as the lightweight command line ("linux-x64"), or null
    /// when it is not that build.
    /// </summary>
    public static string FindRuntime()
    {
        return ReadRuntime(AppContext.GetData(SwitchName));
    }

    /// <summary>
    /// The runtime identifier in the runtimeconfig value, or null when there is none.
    /// </summary>
    public static string ReadRuntime(object data)
    {
        var text = data as string;

        if(string.IsNullOrWhiteSpace(text))
            return null;

        return text.Trim();
    }
}