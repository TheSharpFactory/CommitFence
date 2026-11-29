using System.Runtime.InteropServices;

namespace CF.Adapters.Machine;

/// <summary>
/// Tells Windows that the user's environment changed, so that programs started afterwards from the desktop see the new
/// PATH without signing out.
/// </summary>
/// <remarks>
/// Windows declares the message, the flags and the timeout as unsigned. The values used here fit in an int and are
/// passed bit for bit, so they are written as int.
/// </remarks>
internal static partial class EnvironmentBroadcast
{
    private static nint EveryWindow { get; } = 0xFFFF;

    private static int SettingChangeMessage { get; } = 0x001A;

    private static int AbortIfHung { get; } = 0x0002;

    private static int TimeoutMilliseconds { get; } = 5000;

    public static void Announce()
    {
        SendMessageTimeout(EveryWindow, SettingChangeMessage, 0, "Environment", AbortIfHung, TimeoutMilliseconds, out _);
    }

    // commitfence:allow CR20-1: the seven parameters are those of the Windows function SendMessageTimeoutW
    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint SendMessageTimeout(nint window, int message, nint wParam, string lParam, int flags, int timeoutMilliseconds, out nint result);
}