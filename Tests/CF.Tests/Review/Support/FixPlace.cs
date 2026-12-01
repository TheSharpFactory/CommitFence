using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Services;
using CF.Languages.CSharp;

namespace CF.Tests.Review.Support;

/// <summary>
/// A folder that holds a settings file and a file of code, with a fix service over it, for the tests of a fix. The rules in
/// the settings are written for the tests.
/// </summary>
internal sealed class FixPlace
{
    private readonly TestFolder _folder;

    public FixPlace(TestFolder folder, CountingFileSystem files, string rules)
    {
        _folder = folder;
        Files = files;
        Repository = new RepositoryLocation(folder.Path, Path.Combine(folder.Path, ".git"));
        File.WriteAllText(Path.Combine(folder.Path, "commitfence.json"), rules);

        var languages = new List<ILanguage> { new CSharpLanguage(new NoProcessRunner(), files) };
        var analyses = new ICodeAnalysis[] { new CSharpCodeAnalysis() };

        Service = new FixService(files, languages, analyses);
    }

    public static string BracesRule { get; } = /*lang=json,strict*/ """{"id":"T-BRACES","language":"csharp","for":"if-statement","severity":"block","title":"An if has braces","require":{"braces":true}}""";

    public static string NoBlankRule { get; } = /*lang=json,strict*/ """{"id":"T-NOBLANK","language":"csharp","for":"statement","severity":"block","title":"No blank line before a statement","require":{"blankLineBefore":false}}""";

    public static string NoWriterRule { get; } = /*lang=json,strict*/ """{"id":"T-NOWRITER","language":"csharp","for":"class","severity":"block","title":"A class is named like its file","require":{"isNamedLikeFile":true}}""";

    public static string NoWriterOnlyUnderSrc { get; } = /*lang=json,strict*/ """{"id":"T-NOWRITER-SRC","language":"csharp","for":"class","severity":"block","title":"A class under src is named like its file","paths":["src/**"],"require":{"isNamedLikeFile":true}}""";

    public static string DisabledRule { get; } = /*lang=json,strict*/ """{"id":"T-OFF","language":"csharp","for":"if-statement","severity":"block","title":"Off","enabled":false,"require":{"braces":true}}""";

    public static string OnlyUnderSrc { get; } = /*lang=json,strict*/ """{"id":"T-SRC","language":"csharp","for":"if-statement","severity":"block","title":"Under src","paths":["src/**"],"require":{"braces":true}}""";

    public CountingFileSystem Files { get; }

    public RepositoryLocation Repository { get; }

    public FixService Service { get; }

    public string PathOf(string file)
    {
        return Path.Combine(_folder.Path, file);
    }

    public void Write(string file, byte[] bytes)
    {
        var path = PathOf(file);

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, bytes);
    }

    public static string SettingsWith(params string[] rules)
    {
        return "{\"rules\":[" + string.Join(",", rules) + "]}";
    }
}