using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Structure;

namespace CF.Core.Services;

/// <inheritdoc cref="ILanguageService" />
public sealed class LanguageService : ILanguageService
{
    private readonly IGit _git;
    private readonly IReadOnlyList<ILanguage> _languages;

    /// <summary>Creates the service for the installed languages.</summary>
    /// <param name="git">Git access for the files in the last commit.</param>
    /// <param name="languages">The languages to describe and match.</param>
    public LanguageService(IGit git, IReadOnlyList<ILanguage> languages)
    {
        _git = git;
        _languages = languages;
    }

    /// <inheritdoc />
    public IReadOnlyList<LanguageReport> Show(string folder)
    {
        var paths = PathsOfLastCommit(folder);

        var languages = new List<LanguageReport>();

        foreach(var language in _languages)
        {
            languages.Add(new LanguageReport(language.Name, language.FileEndings, paths == null ? null : CountOwned(paths, language), language.FullReviewNote));
        }

        return languages;
    }

    /// <inheritdoc />
    public PathMatches FindFiles(string folder, string languageId, string pattern)
    {
        var language = RuleLanguages.Find(_languages, languageId);
        var paths = language == null ? null : PathsOfLastCommit(folder);

        if(paths == null)
            return null;

        var patterns = new List<string> { pattern };

        var matches = new List<string>();

        foreach(var path in paths)
        {
            if(language.OwnsFile(path) && PathFilter.Matches(patterns, path))
                matches.Add(path);
        }

        return new PathMatches(matches);
    }

    private static int CountOwned(IReadOnlyList<string> paths, ILanguage language)
    {
        var count = 0;

        foreach(var path in paths)
        {
            if(language.OwnsFile(path))
                count++;
        }

        return count;
    }

    /// <summary>
    /// The files the last commit holds, or null when the folder is not in a repository, the repository has no commit, or git cannot be run.
    /// </summary>
    private IReadOnlyList<string> PathsOfLastCommit(string folder)
    {
        try
        {
            var repository = _git.FindRepository(folder);
            var commit = repository == null ? null : _git.ResolveCommit(repository, "HEAD");
            var tree = commit == null ? null : _git.ResolveTree(repository, commit);

            return tree == null ? null : _git.ListFiles(repository, tree, string.Empty);
        }
        catch(GitException)
        {
            return null;
        }
    }
}