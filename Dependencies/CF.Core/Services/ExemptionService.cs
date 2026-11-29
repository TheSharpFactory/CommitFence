using System;
using System.Collections.Generic;
using System.Threading;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Review;

namespace CF.Core.Services;

/// <inheritdoc cref="IExemptionService" />
public sealed class ExemptionService : IExemptionService
{
    private readonly IGit _git;
    private readonly IReadOnlyList<ILanguage> _languages;

    /// <summary>Creates the service for the installed languages.</summary>
    /// <param name="git">Git access for reading the committed repository tree.</param>
    /// <param name="languages">The languages that can read exemptions.</param>
    public ExemptionService(IGit git, IReadOnlyList<ILanguage> languages)
    {
        _git = git;
        _languages = languages;
    }

    /// <inheritdoc />
    public ExemptionScan Scan(string folder, bool withLines, CancellationToken cancellationToken)
    {
        try
        {
            var repository = _git.FindRepository(folder);

            if(repository == null)
                throw new ExemptionScanException($"{folder} is not in a Git repository.");

            var branch = _git.CheckedOutBranch(repository);
            var commit = _git.ResolveCommit(repository, "HEAD");
            var tree = commit == null ? null : _git.ResolveTree(repository, commit);

            if(commit == null || tree == null)
                return ExemptionScan.NoCommit(branch);

            return ExemptionScan.Of(branch, commit, ReadFiles(repository, tree, withLines, cancellationToken), repository.WorkFolder);
        }
        catch(GitException exception)
        {
            throw new ExemptionScanException(exception.Message, exception);
        }
        catch(AggregateException exception)
        {
            foreach(var failure in exception.InnerExceptions)
            {
                if(failure is GitException git)
                    throw new ExemptionScanException(git.Message, git);
            }

            throw;
        }
    }

    private List<ExemptionEntry> ReadFiles(RepositoryLocation repository, string tree, bool withLines, CancellationToken cancellationToken)
    {
        var owned = new List<OwnedExemptionFile>();

        foreach(var path in _git.ListFiles(repository, tree, string.Empty))
        {
            var language = ReviewLanguages.OwnerOf(_languages, path);

            if(language != null)
                owned.Add(new OwnedExemptionFile(path, language));
        }

        var reader = new ExemptionFileReader(_git, repository, tree, withLines);
        var scan = new ExemptionScanWork(reader, owned, cancellationToken);

        return scan.Run();
    }
}