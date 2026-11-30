using System;
using System.Collections.Generic;
using CF.Core.Services;

namespace CF.App.Tests.Support;

/// <summary>
/// The languages of a build, as the test sets them.
/// </summary>
internal sealed class FakeLanguageService : ILanguageService
{
    private static readonly string[] _csharpExtensions = new string[] { ".cs" };

    public IReadOnlyList<LanguageReport> Reports { get; set; } = new LanguageReport[] { new LanguageReport("C#", _csharpExtensions, 502, "A full review judges them with the reference assemblies of the repository's .NET SDK.") };

    public IReadOnlyList<LanguageReport> Show(string folder)
    {
        return Reports;
    }

    public IReadOnlyList<string> Tracked { get; set; } = Array.Empty<string>();

    public PathMatches FindFiles(string folder, string languageId, string pattern)
    {
        var start = pattern.Replace("**", "").TrimEnd('*');
        var matches = new List<string>();

        foreach(var path in Tracked)
        {
            if(path.StartsWith(start, StringComparison.Ordinal))
                matches.Add(path);
        }

        return new PathMatches(matches);
    }
}