using System;
using System.Collections.Generic;
using System.Text;
using CF.Core.Changes;
using CF.Core.Ports;
using CF.Core.Texts;

namespace CF.Adapters.Git;

/// <summary>
/// Finds the modified sources that git runs through a filter with a clean command or a process before it compares them
/// with the index, for <see cref="UnstagedGitDiff" />, which cannot give their changed lines; and lists the changed files
/// when a filter kept git from listing them.
/// </summary>
internal sealed class UnstagedGitFilters
{
    private static string FilterAttribute { get; } = "filter";
    private static string FilterSection { get; } = "filter.";
    private static string CleanVariable { get; } = ".clean";
    private static string ProcessVariable { get; } = ".process";
    private static string NotRequired { get; } = ".required=false";
    private static string CleaningFiltersPattern { get; } = "^filter\\..*\\.(clean|process)$";
    private static int FilteredSourcesNamed { get; } = 3;
    private static string UnspecifiedAttribute { get; } = "unspecified";
    private static string SetAttribute { get; } = "set";
    private static string UnsetAttribute { get; } = "unset";

    private readonly GitRunner _git;

    public UnstagedGitFilters(GitRunner git)
    {
        _git = git;
    }

    /// <summary>
    /// Why the changed lines of the modified sources cannot be given: git compares a file whose attributes name a filter
    /// with a clean command or a process only after that command rewrote it, so the lines of its patch are lines of the
    /// rewritten text, which need not be the lines of the working file even when both have as many. Nothing when no
    /// modified source goes through such a filter.
    /// </summary>
    /// <remarks>
    /// Only the modified sources are asked about, in one reading of their attributes with git's own rules (the working
    /// folder, then the same index); the filters are read from git's settings only when one of them names a filter. An
    /// addition is reviewed whole and needs no line of git's, a file no language reads is not judged by its lines, and a
    /// filter that names no clean command or process, which git ignores when it compares, does not count.
    /// </remarks>
    /// <param name="repository">The repository.</param>
    /// <param name="environment">The environment of the reading, which names the index its other commands read.</param>
    /// <param name="files">The tracked files the reading found changed.</param>
    /// <returns>The reason, or nothing when the lines can be given.</returns>
    /// <exception cref="GitException">Git could not run one of its commands, or ran out of time.</exception>
    public string FilteredSourcesFailure(RepositoryLocation repository, Dictionary<string, string> environment, List<ChangedFile> files)
    {
        var sources = ModifiedSourcesOf(files);

        if(sources.Count == 0)
            return null;

        var named = FiltersNamedBy(repository, environment, sources);

        if(named == null)
            return "git described the attributes of the changed sources in a form CommitFence does not read; review again";

        if(named.Count == 0)
            return null;

        var cleaning = CleaningFilters(repository, environment);
        var filtered = new List<string>();

        foreach(var source in sources)
        {
            if(named.TryGetValue(source, out var filter) && cleaning.Contains(filter))
                filtered.Add($"{source} through the filter {filter}");
        }

        if(filtered.Count == 0)
            return null;

        return DescribeFiltered(filtered);
    }

    /// <summary>
    /// Runs a listing with no filter required, for this one command: where a filter fails, git compares the bytes of the
    /// file as they are, as it does for every filter its settings do not require.
    /// </summary>
    /// <param name="repository">The repository.</param>
    /// <param name="environment">The environment of the reading.</param>
    /// <param name="listing">The arguments of the listing.</param>
    /// <returns>What git answered; it can have failed for another reason.</returns>
    /// <exception cref="GitException">Git's settings could not be read, or git ran out of time.</exception>
    public ProcessResult ListRequiringNoFilter(RepositoryLocation repository, Dictionary<string, string> environment, List<string> listing)
    {
        var arguments = new List<string>();

        foreach(var filter in CleaningFilters(repository, environment))
        {
            arguments.Add("-c");
            arguments.Add(FilterSection + filter + NotRequired);
        }

        arguments.AddRange(listing);

        return _git.Run(repository, arguments, environment, null);
    }

    /// <summary>
    /// Lists by name, with git's settings as they are, the files of <see cref="FilteredPaths" /> that are not left out, so
    /// that a filter <see cref="ListRequiringNoFilter" /> let pass on one of them fails here as it does in git.
    /// </summary>
    /// <param name="repository">The repository.</param>
    /// <param name="environment">The environment of the reading.</param>
    /// <param name="listing">The arguments of the listing.</param>
    /// <param name="paths">The filtered paths that are not left out.</param>
    /// <exception cref="GitException">A filter that is required failed on one of the files, or git could not run one of the
    /// commands.</exception>
    public void RunFiltersOf(RepositoryLocation repository, Dictionary<string, string> environment, List<string> listing, List<string> paths)
    {
        for(var i = 0; i < paths.Count; i += UnstagedGitDiff.FilesPerCommand)
        {
            var arguments = new List<string>(listing);
            var end = Math.Min(i + UnstagedGitDiff.FilesPerCommand, paths.Count);

            arguments.Add("--");

            for(var j = i; j < end; j++)
            {
                arguments.Add(paths[j]);
            }

            _git.RunChecked(repository, arguments, environment, null);
        }
    }

    /// <summary>
    /// The tracked files that go through a filter with a clean command or a process, changed or not: a listing with no
    /// filter required leaves out one whose bytes are those of the index, though its filter may be what failed.
    /// </summary>
    /// <param name="repository">The repository.</param>
    /// <param name="environment">The environment of the reading.</param>
    /// <returns>The paths, in git's order.</returns>
    /// <exception cref="GitException">Git could not run one of the commands, or answered in an unknown form.</exception>
    public List<string> FilteredPaths(RepositoryLocation repository, Dictionary<string, string> environment)
    {
        var tracked = TrackedPaths(repository, environment);
        var named = FiltersNamedBy(repository, environment, tracked);

        if(named == null)
            throw new GitException("git described the attributes of the tracked files in a form CommitFence does not read");

        var cleaning = CleaningFilters(repository, environment);
        var filtered = new List<string>();

        foreach(var path in tracked)
        {
            if(named.TryGetValue(path, out var filter) && cleaning.Contains(filter))
                filtered.Add(path);
        }

        return filtered;
    }

    private List<string> TrackedPaths(RepositoryLocation repository, Dictionary<string, string> environment)
    {
        var arguments = UnstagedGitDiff.CommonArguments();

        arguments.AddRange(new string[] { "ls-files", "-z" });

        var listing = _git.RunChecked(repository, arguments, environment, null);
        var paths = new List<string>();
        var remaining = listing.AsSpan();

        while(remaining.Length > 0)
        {
            paths.Add(TextPieces.TakeNext(ref remaining, '\0').ToString());
        }

        return paths;
    }

    private static List<string> ModifiedSourcesOf(List<ChangedFile> files)
    {
        var sources = new List<string>();

        foreach(var file in files)
        {
            if(file.Status == ChangeStatus.Modified && file.Language != null)
                sources.Add(file.Path);
        }

        return sources;
    }

    /// <summary>
    /// The filter each file's attributes name, by path; a file whose attribute is unspecified, set or unset is not
    /// among them, since git's filters are only ever named by a value. Nothing when git's answer has another shape.
    /// </summary>
    private Dictionary<string, string> FiltersNamedBy(RepositoryLocation repository, Dictionary<string, string> environment, List<string> paths)
    {
        var arguments = UnstagedGitDiff.CommonArguments();

        arguments.AddRange(new string[] { "check-attr", "-z", "--stdin", FilterAttribute });

        var input = new StringBuilder();

        foreach(var name in paths)
        {
            input.Append(name).Append('\0');
        }

        var answer = _git.RunChecked(repository, arguments, environment, input.ToString());
        var named = new Dictionary<string, string>(StringComparer.Ordinal);
        var remaining = answer.AsSpan();
        var described = 0;

        while(remaining.Length > 0)
        {
            var path = TextPieces.TakeNext(ref remaining, '\0');

            if(remaining.Length == 0)
                return null;

            var attribute = TextPieces.TakeNext(ref remaining, '\0');

            if(remaining.Length == 0 || !attribute.SequenceEqual(FilterAttribute))
                return null;

            var value = TextPieces.TakeNext(ref remaining, '\0').ToString();

            described++;

            if(!IsNoFilter(value))
                named[path.ToString()] = value;
        }

        if(described != paths.Count)
            return null;

        return named;
    }

    private static bool IsNoFilter(string value)
    {
        return string.CompareOrdinal(value, UnspecifiedAttribute) == 0 || string.CompareOrdinal(value, SetAttribute) == 0 || string.CompareOrdinal(value, UnsetAttribute) == 0;
    }

    /// <summary>
    /// The filters git's settings give a clean command or a process that is not empty: the ones git runs on a working file
    /// before it compares it with the index. Their names keep their case, as git matches them.
    /// </summary>
    private HashSet<string> CleaningFilters(RepositoryLocation repository, Dictionary<string, string> environment)
    {
        var arguments = UnstagedGitDiff.CommonArguments();

        arguments.AddRange(new string[] { "config", "-z", "--get-regexp", CleaningFiltersPattern });

        var result = _git.Run(repository, arguments, environment, null);
        var filters = new HashSet<string>(StringComparer.Ordinal);

        // git config ends with 1 when no setting matches
        if(result.ExitCode == 1)
            return filters;

        if(result.ExitCode != 0)
            throw new GitException(GitRunner.Describe(arguments, result));

        var remaining = result.Output.AsSpan();

        while(remaining.Length > 0)
        {
            var setting = TextPieces.TakeNext(ref remaining, '\0');
            var filter = CleaningFilterOf(setting);

            if(filter != null)
                filters.Add(filter);
        }

        return filters;
    }

    /// <summary>
    /// The filter one setting of <c>config -z</c> (<c>filter.name.clean</c>, a line break, the command) gives a command to;
    /// nothing for a setting without a value or with an empty one, which git does not run.
    /// </summary>
    private static string CleaningFilterOf(ReadOnlySpan<char> setting)
    {
        var lineBreak = setting.IndexOf('\n');

        if(lineBreak < 0 || lineBreak == setting.Length - 1)
            return null;

        var key = setting.Slice(0, lineBreak);
        var suffix = key.EndsWith(CleanVariable, StringComparison.Ordinal) ? CleanVariable.Length : ProcessVariable.Length;

        if(key.Length <= FilterSection.Length + suffix)
            return null;

        return key.Slice(FilterSection.Length, key.Length - FilterSection.Length - suffix).ToString();
    }

    private static string DescribeFiltered(List<string> filtered)
    {
        var advice = "so the lines its patch names may not be the lines in the working folder; stage the change and review it staged, or review the folder";

        if(filtered.Count == 1)
            return $"git runs {filtered[0]} before it compares it with the index, {advice}";

        var shown = new List<string>();

        for(var i = 0; i < filtered.Count && i < FilteredSourcesNamed; i++)
        {
            shown.Add(filtered[i]);
        }

        var more = filtered.Count > FilteredSourcesNamed ? $" and {filtered.Count - FilteredSourcesNamed} more" : string.Empty;

        return $"git runs {filtered.Count} changed sources through a filter before it compares them with the index ({string.Join(", ", shown)}{more}), {advice}";
    }
}