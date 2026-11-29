using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Services;

namespace CF.App.Tests.Support;

/// <summary>
/// The languages of a build, as the test sets them.
/// </summary>
internal sealed class FakeLanguageService : ILanguageService
{
    public IReadOnlyList<LanguageReport> Reports { get; set; } = new LanguageReport[] { new LanguageReport("C#", [".cs"], 502, "A full review builds them with the repository's .NET SDK.") };

    public IReadOnlyList<LanguageReport> Show(string folder)
    {
        return Reports;
    }

    public IReadOnlyList<string> Tracked { get; set; } = Array.Empty<string>();

    public PathMatches FindFiles(string folder, string languageId, string pattern)
    {
        var start = pattern.Replace("**", "");

        return new PathMatches(Tracked.Where(path => path.StartsWith(start.TrimEnd('*'), StringComparison.Ordinal)).ToList());
    }
}