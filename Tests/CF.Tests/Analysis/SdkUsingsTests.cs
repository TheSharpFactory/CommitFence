using System;
using System.IO;
using CF.Analysis;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// Checks how the usings the .NET SDK adds are read from the installed SDK's own file.
/// </summary>
public sealed class SdkUsingsTests
{
    /// <summary>
    /// The group of the newest SDK, by number, is read from its file; a folder with no SDK, or an SDK whose file has no such
    /// group, gives none, so the caller can say the list could not be read.
    /// </summary>
    [Fact]
    public void TheGroupOfTheNewestSdkIsRead()
    {
        var root = Path.Combine(TestPaths.Temp, "cf-dotnet-" + Guid.NewGuid().ToString("N"));
        var plain = Path.Combine(TestPaths.Temp, "cf-dotnet-" + Guid.NewGuid().ToString("N"));

        try
        {
            AddSdk(root, "9.0.306", "<ItemGroup Condition=\"'$(ImplicitUsings)' == 'enable'\"><Using Include=\"Old\" /></ItemGroup>");
            AddSdk(root, "11.0.100", "<ItemGroup Condition=\"'$(ImplicitUsings)' == 'true' Or '$(ImplicitUsings)' == 'enable'\"><Using Include=\"New\" /></ItemGroup>");
            AddSdk(plain, "11.0.100", "<ItemGroup><Using Include=\"Other\" /></ItemGroup>");

            var found = SdkUsings.In(root);

            Assert.Equal(Path.Combine(root, "sdk", "11.0.100", "Sdks", "Microsoft.NET.Sdk", "targets", "Microsoft.NET.Sdk.CSharp.props"), found.File);
            Assert.Equal("New", Assert.Single(found.Group.Elements()).Attribute("Include").Value);
            Assert.Null(SdkUsings.In(plain).Group);
            Assert.Null(SdkUsings.In(Path.Combine(root, "nothing-here")).Group);
        }
        finally
        {
            Directory.Delete(root, true);
            Directory.Delete(plain, true);
        }
    }

    private static void AddSdk(string root, string version, string group)
    {
        var targets = Path.Combine(root, "sdk", version, "Sdks", "Microsoft.NET.Sdk", "targets");

        Directory.CreateDirectory(targets);
        File.WriteAllText(Path.Combine(targets, "Microsoft.NET.Sdk.CSharp.props"), "<Project>" + group + "</Project>");
    }
}