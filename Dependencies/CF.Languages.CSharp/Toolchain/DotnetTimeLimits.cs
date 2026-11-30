using System;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// How long each use of dotnet may run before it is stopped. A hook must end: a command that hangs is never a pass.
/// </summary>
internal static class DotnetTimeLimits
{
    /// <summary>
    /// Asking dotnet which SDK it would use. It only reads global.json and the installed SDKs.
    /// </summary>
    public static readonly TimeSpan SdkQuestion = TimeSpan.FromMinutes(1);
}