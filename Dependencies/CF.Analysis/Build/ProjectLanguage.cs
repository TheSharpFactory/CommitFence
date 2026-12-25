using System;
using System.Runtime.Versioning;
using Microsoft.CodeAnalysis.CSharp;

namespace CF.Analysis.Build;

/// <summary>
/// The oldest version of C# the builds of a project compile its code as, told from the properties their evaluations left.
/// One build whose version cannot be told leaves the whole project without one.
/// </summary>
internal sealed class ProjectLanguage
{
    private static string LangVersion { get; } = "LangVersion";

    // from .NET 5, with C# 9, the SDK counts both versions up together; what an older framework gets is not needed
    private static FrameworkName FirstInStep { get; } = TargetFrameworkName.Of("net5.0");

    private static int AheadOfFramework { get; } = 4;

    private Version _oldest;
    private bool _hasUnknown;

    /// <summary>The version; null when a build's version cannot be told, or when there is no build.</summary>
    public Version Oldest
    {
        get { return _hasUnknown ? null : _oldest; }
    }

    /// <summary>
    /// Counts in a build whose version cannot be told.
    /// </summary>
    public void AddUnknown()
    {
        _hasUnknown = true;
    }

    /// <summary>
    /// Counts in one build of the project.
    /// </summary>
    /// <param name="evaluation">The evaluation of the build, once it has run.</param>
    public void Add(ProjectEvaluation evaluation)
    {
        // a file the evaluation does not follow may set the version
        var version = evaluation.FollowsEveryFile ? VersionOf(evaluation.Properties) : null;

        if(version == null)
        {
            AddUnknown();
            return;
        }

        if(_oldest == null || version < _oldest)
            _oldest = version;
    }

    private static Version VersionOf(BuildProperties properties)
    {
        var written = properties.Get(LangVersion);

        // a file sets it to something that cannot be told
        if(!written.Known && properties.OriginOf(LangVersion) != null)
            return null;

        if(written.Known && written.Text.Length > 0)
            return Named(written.Text);

        var framework = properties.Get(BuildProperties.TargetFramework);

        return framework.Known ? OfFramework(framework.Text) : null;
    }

    // the compiler reads the words and numbers; latest and preview are at least the newest version it has a number for
    private static Version Named(string text)
    {
        if(!LanguageVersionFacts.TryParse(text, out var named))
            return null;

        if(named == LanguageVersion.Preview)
            named = LanguageVersion.Latest;

        var number = (int)named.MapSpecifiedToEffectiveVersion();

        // C# 7 is 7, C# 7.3 is 703 and C# 10 is 1000
        return number < 100 ? new Version(number, 0) : new Version(number / 100, number % 100);
    }

    private static Version OfFramework(string targetFramework)
    {
        var framework = TargetFrameworkName.Of(targetFramework);

        if(framework == null || string.CompareOrdinal(framework.Identifier, FirstInStep.Identifier) != 0 || framework.Version < FirstInStep.Version)
            return null;

        return new Version(framework.Version.Major + AheadOfFramework, 0);
    }
}