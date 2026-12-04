using System;
using System.IO;
using System.Threading;
using System.Xml;
using System.Xml.Linq;
using CF.Analysis.Build;

namespace CF.Analysis;

/// <summary>
/// Reads the usings the installed .NET SDK adds to a C# project with ImplicitUsings, from the SDK's own file: no list of
/// namespaces is written in the product.
/// </summary>
internal static class SdkUsings
{
    private static readonly Lazy<SdkUsingList> _installed = new Lazy<SdkUsingList>(Locate, LazyThreadSafetyMode.PublicationOnly);

    private static string SdkFolder { get; } = "sdk";

    private static string PropsPath { get; } = Path.Combine("Sdks", "Microsoft.NET.Sdk", "targets", "Microsoft.NET.Sdk.CSharp.props");

    private static string GroupProperty { get; } = "$(ImplicitUsings)";

    /// <summary>
    /// The list of the newest SDK of the .NET the analysis reads against, found once.
    /// </summary>
    /// <returns>The list; its group is null when it could not be read.</returns>
    public static SdkUsingList Installed()
    {
        return _installed.Value;
    }

    /// <summary>
    /// The list of the newest SDK under one installation folder of the .NET.
    /// </summary>
    /// <param name="dotnetRoot">The folder that holds the <c>sdk</c> folder of the .NET.</param>
    /// <returns>The list; its group is null when there is no SDK, the file does not parse, or it has no such group.</returns>
    public static SdkUsingList In(string dotnetRoot)
    {
        var sdks = Path.Combine(dotnetRoot, SdkFolder);
        var newest = ReferenceAssemblies.NewestFolder(sdks, string.Empty);

        if(newest == null)
            return new SdkUsingList(sdks, null);

        var file = Path.Combine(newest, PropsPath);

        return new SdkUsingList(file, GroupIn(file));
    }

    private static SdkUsingList Locate()
    {
        var root = ReferenceAssemblies.InstalledRoot();

        if(root == null)
            return new SdkUsingList(SdkFolder, null);

        return In(root);
    }

    private static XElement GroupIn(string file)
    {
        var document = Read(file);

        if(document == null || document.Root == null)
            return null;

        foreach(var element in document.Root.Elements())
        {
            if(!string.Equals(element.Name.LocalName, BuildNames.ItemGroup, StringComparison.Ordinal))
                continue;

            var condition = element.Attribute(BuildNames.Condition);

            // MSBuild names properties without regard to case

            if(condition != null && condition.Value.AsSpan().Contains(GroupProperty.AsSpan(), StringComparison.OrdinalIgnoreCase))
                return element;
        }

        return null;
    }

    private static XDocument Read(string file)
    {
        try
        {
            return XDocument.Load(file);
        }
        catch(IOException)
        {
            return null;
        }
        catch(UnauthorizedAccessException)
        {
            return null;
        }
        catch(XmlException)
        {
            return null;
        }
    }
}