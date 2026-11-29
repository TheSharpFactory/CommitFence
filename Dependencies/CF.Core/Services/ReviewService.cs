using System.Collections.Generic;
using CF.Core.Changes;
using CF.Core.Review;

namespace CF.Core.Services;

/// <summary>
/// The one entry the programs call to review code: named files go to the review of named files, and what a push, the
/// staged content or a range changes goes to the review of a tree.
/// </summary>
public sealed class ReviewService : IReviewService
{
    private readonly NamedFilesReview _namedFiles;
    private readonly TreeReview _tree;
    private readonly PushScopeFinder _pushScope;
    private readonly StagedScopeFinder _staged;

    /// <summary>
    /// Creates the service.
    /// </summary>
    /// <param name="namedFiles">The reviewer for files supplied by name.</param>
    /// <param name="tree">The reviewer for a repository tree.</param>
    /// <param name="pushScope">The resolver for changes a push would send.</param>
    /// <param name="staged">The resolver for staged changes, or null when unavailable.</param>
    public ReviewService(NamedFilesReview namedFiles, TreeReview tree, PushScopeFinder pushScope, StagedScopeFinder staged = null)
    {
        _namedFiles = namedFiles;
        _tree = tree;
        _pushScope = pushScope;
        _staged = staged;
    }

    /// <inheritdoc />
    public ReviewResult ReviewFiles(string settingsPath, IReadOnlyList<FileToReview> files, bool quick = false)
    {
        return _namedFiles.Review(settingsPath, files, quick);
    }

    /// <inheritdoc />
    public ReviewResult ReviewChanges(string folder, ReviewScope scope, string settingsPath)
    {
        return _tree.Review(folder, scope, settingsPath);
    }

    /// <inheritdoc />
    public PushScopeAnswer FindPushScope(string folder)
    {
        return _pushScope.Find(folder);
    }

    /// <inheritdoc />
    public StagedAnswer FindStaged(string folder)
    {
        var staged = _staged == null ? null : _staged.Find(folder);

        return staged == null ? StagedAnswer.Unknown("The staged changes cannot be read here.") : staged;
    }

    /// <inheritdoc />
    public PushScopeAnswer FindPushScope(string folder, string branch)
    {
        return _pushScope.Find(folder, branch);
    }
}