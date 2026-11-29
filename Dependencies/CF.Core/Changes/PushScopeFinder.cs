using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Ports;

namespace CF.Core.Changes;

/// <summary>
/// Finds what <c>git push</c> would send for the branch that is checked out, as git would tell the pre-push hook: the
/// branch and its commit, and the destination ref and its tracked commit on the configured push remote.
/// </summary>
public sealed class PushScopeFinder
{
    private static string HeadsPrefix { get; } = "refs/heads/";
    private static string PreferredRemote { get; } = "origin";

    private readonly IGit _git;

    /// <summary>
    /// Creates the finder.
    /// </summary>
    /// <param name="git">Answers the questions about the repository.</param>
    public PushScopeFinder(IGit git)
    {
        _git = git;
    }

    /// <summary>
    /// Answers for the repository that holds the folder.
    /// </summary>
    /// <param name="folder">A folder inside the repository.</param>
    /// <returns>The push of the branch that is checked out, or why there is none.</returns>
    public PushScopeAnswer Find(string folder)
    {
        return Find(folder, null);
    }

    /// <summary>Answers for the named branch, or for the current branch when no name is given.</summary>
    /// <param name="folder">A folder inside the repository.</param>
    /// <param name="branch">The branch to answer for, or nothing for the branch that is checked out.</param>
    /// <returns>The push of the branch, or why there is none.</returns>
    public PushScopeAnswer Find(string folder, string branch)
    {
        try
        {
            return FindInRepository(folder, branch);
        }
        catch(GitException exception)
        {
            return PushScopeAnswer.None("git could not be asked: " + exception.Message, string.Empty);
        }
    }

    private PushScopeAnswer FindInRepository(string folder, string wantedBranch)
    {
        var repository = _git.FindRepository(folder);

        if(repository == null)
            return PushScopeAnswer.None("The folder is not inside a git repository.", string.Empty);

        var branch = wantedBranch;

        if(branch == null)
            branch = _git.CheckedOutBranch(repository);

        if(branch == null)
            return PushScopeAnswer.None("No branch is checked out (HEAD is detached), so there is no push to review.", string.Empty);

        if(branch.StartsWith(HeadsPrefix, StringComparison.Ordinal))
            branch = branch.AsSpan(HeadsPrefix.Length).ToString();

        var revision = wantedBranch == null ? "HEAD" : HeadsPrefix + branch;
        var commit = _git.ResolveCommit(repository, revision);

        if(commit == null && wantedBranch != null)
            return PushScopeAnswer.None($"'{wantedBranch}' is not a local branch with a commit. Choose a branch with --head, or use --base and --head for a range.", branch);

        if(commit == null)
            return PushScopeAnswer.None($"The branch {branch} has no commit yet, so there is nothing to push.", branch);

        var remotes = _git.RemoteNames(repository);

        if(remotes.Count == 0)
            return PushScopeAnswer.None($"This repository has no remote, so the branch {branch} has nowhere to be pushed.", branch);

        var remote = _git.ConfiguredPushRemote(repository, branch);

        if(remote != null && remote != "." && !remotes.Contains(remote))
            return PushScopeAnswer.None($"The configured push remote '{remote}' for {branch} is not a remote of this repository.", branch);

        var choice = ChooseTarget(repository, branch, remotes, remote);

        if(choice.Target == null)
            return PushScopeAnswer.None(choice.Problem, branch);

        return PushScopeAnswer.Found(ScopeOfPush(repository, branch, commit, choice.Target), branch, choice.Target.RemoteName);
    }

    private ReviewScope ScopeOfPush(RepositoryLocation repository, string branch, string commit, BranchUpstream target)
    {
        var trackedBranch = target.RemoteRef.AsSpan(HeadsPrefix.Length).ToString();
        var tracking = _git.ResolveCommit(repository, $"refs/remotes/{target.RemoteName}/{trackedBranch}");
        var remoteObject = tracking;

        if(remoteObject == null)
            remoteObject = new string('0', commit.Length);

        var url = _git.RemoteUrl(repository, target.RemoteName);

        if(url == null)
            url = target.RemoteName;

        var pushed = PushedRefs.FromRefs(new List<PushedRef> { new PushedRef(HeadsPrefix + branch, commit, target.RemoteRef, remoteObject) });

        return ReviewScope.ForPush(target.RemoteName, url, pushed).WithSource(ReviewSource.CommandLine);
    }

    /// <summary>
    /// The branch on the remote that git would push to: the remote is chosen first, then <c>push.default</c> decides
    /// the branch. Nothing, with the reason, when git itself would refuse the push.
    /// </summary>
    private PushTargetChoice ChooseTarget(RepositoryLocation repository, string branch, IReadOnlyList<string> remotes, string configuredRemote)
    {
        var upstream = _git.Upstream(repository, branch);
        var remote = ChooseRemote(configuredRemote, upstream, remotes);
        var followed = FindFollowedUpstream(upstream, remote);
        var sameName = new BranchUpstream(remote, HeadsPrefix + branch);

        var pushDefault = ReadPushDefault(repository);

        if(pushDefault == "upstream" || pushDefault == "tracking")
        {
            if(followed == null)
                return new PushTargetChoice(null, $"push.default is {pushDefault}, but {branch} does not follow a branch of {remote}, so git would not push it.");

            return new PushTargetChoice(followed, string.Empty);
        }

        if(pushDefault != "current" && followed != null && followed.RemoteRef != sameName.RemoteRef)
        {
            var followedBranch = followed.RemoteRef.AsSpan(HeadsPrefix.Length).ToString();

            return new PushTargetChoice(null, $"Git would refuse to push {branch}: it follows {followedBranch} on {remote} and push.default is {pushDefault}, which needs the same name. Set push.default to upstream or current, or rename the branch.");
        }

        return new PushTargetChoice(sameName, string.Empty);
    }

    /// <summary>
    /// The remote git pushes to: the configured one, else the remote the branch follows, else the preferred remote, else
    /// the first one.
    /// </summary>
    private static string ChooseRemote(string configuredRemote, BranchUpstream upstream, IReadOnlyList<string> remotes)
    {
        if(configuredRemote != null && configuredRemote != ".")
            return configuredRemote;

        if(upstream != null && remotes.Contains(upstream.RemoteName))
            return upstream.RemoteName;

        if(remotes.Contains(PreferredRemote))
            return PreferredRemote;

        return remotes[0];
    }

    private static BranchUpstream FindFollowedUpstream(BranchUpstream upstream, string remote)
    {
        if(upstream != null && upstream.RemoteName == remote && upstream.RemoteRef.StartsWith(HeadsPrefix, StringComparison.Ordinal))
            return upstream;

        return null;
    }

    private string ReadPushDefault(RepositoryLocation repository)
    {
        var pushDefault = _git.PushDefault(repository);

        if(pushDefault == null)
            return "simple";

        return pushDefault.ToLowerInvariant();
    }
}