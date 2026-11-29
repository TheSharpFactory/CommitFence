using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CF.Core.Collections;
using CF.Core.Setup;
using Xunit;

namespace CF.Tests.Review.Support;

/// <summary>
/// A repository of a <see cref="GitSandbox" /> and the bare repository it pushes to.
/// </summary>
internal sealed class SandboxRepository
{
    private readonly GitSandbox _sandbox;

    public SandboxRepository(GitSandbox sandbox, string folder, string remote)
    {
        _sandbox = sandbox;
        Folder = folder;
        Remote = remote;
    }

    public string Folder { get; }

    public string Remote { get; }

    public void Write(string path, string text)
    {
        var full = Path.Combine(Folder, path);

        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, text);
    }

    public string Git(params string[] arguments)
    {
        return _sandbox.Git(Folder, arguments);
    }

    public string Commit(string message)
    {
        Git("add", "-A");
        Git("commit", "-q", "-m", message);

        return Git("rev-parse", "HEAD");
    }

    /// <summary>
    /// What the remote holds: each ref and its object, one to a line.
    /// </summary>
    public string RemoteRefs()
    {
        return _sandbox.Git(Remote, "for-each-ref", "--format=%(refname) %(objectname)");
    }

    /// <summary>
    /// The team's hook: the line installed by init, followed by a command that
    /// succeeds, so that a failure that is lost on the way shows as a push that goes through.
    /// </summary>
    public void InstallTeamHook()
    {
        var init = _sandbox.RunProgram(Folder, "init");

        Assert.True(init.ExitCode == 0, "init ended with " + init.ExitCode + ": " + init.Error);
        var hook = Path.Combine(Folder, ".git", "hooks", "pre-push");

        Assert.StartsWith("#!/bin/sh\n" + HookLine.PrePush + "\n", File.ReadAllText(hook), StringComparison.Ordinal);
        File.AppendAllText(hook, "exit 0\n");
    }

    /// <summary>
    /// A project that builds and a team's rules, committed with the source files given.
    /// </summary>
    public void WriteProject(string rules, params FileText[] files)
    {
        Write("Demo.csproj", ReviewSources.ProjectFile + "\n");
        Write(".gitignore", "bin/\nobj/\n");
        Write("README.txt", "readme\n");
        Write("commitfence.json", rules);
        foreach(var file in files)
        {
            Write(file.Path, file.Text);
        }
    }

    /// <summary>
    /// What the developer owns, as one text: the index, the settings, the hooks, every ref but the remote's, the stash,
    /// every file of the working folder and the status. Taking it changes none of them.
    /// </summary>
    public string CaptureDeveloperState()
    {
        var state = new StringBuilder();

        state.AppendLine("index " + HashOf(Path.Combine(Folder, ".git", "index")));
        state.AppendLine("config " + HashOf(Path.Combine(Folder, ".git", "config")));
        AppendFiles(state, "hook", Path.Combine(Folder, ".git", "hooks"));
        state.AppendLine("head " + Git("rev-parse", "HEAD"));
        state.AppendLine("branch " + Git("symbolic-ref", "-q", "HEAD"));
        state.AppendLine("refs " + Git("for-each-ref", "--format=%(refname) %(objectname)", "refs/heads", "refs/tags", "refs/stash"));
        state.AppendLine("stash " + Git("stash", "list"));
        AppendFiles(state, "file", Folder, ".git");
        state.AppendLine("status " + Git("status", "--porcelain"));

        return state.ToString();
    }

    /// <summary>
    /// An unstaged edit, an untracked file and an entry in the stash.
    /// </summary>
    public void LeaveWorkInProgress()
    {
        File.AppendAllText(Path.Combine(Folder, "README.txt"), "stashed\n");
        Git("stash");
        File.AppendAllText(Path.Combine(Folder, "README.txt"), "unstaged edit\n");
        Write("notes.txt", "untracked\n");
    }

    private static void AppendFiles(StringBuilder state, string label, string folder, string skippedFolder = null)
    {
        if(!Directory.Exists(folder))
            return;

        var files = new List<string>();
        var skippedPrefix = skippedFolder != null ? skippedFolder + "/" : null;

        foreach(var path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(folder, path).Replace('\\', '/');

            if(skippedPrefix == null || !relative.StartsWith(skippedPrefix, StringComparison.Ordinal))
                files.Add(relative);
        }

        StableSort.Sort(files, string.CompareOrdinal);
        foreach(var file in files)
        {
            state.AppendLine($"{label} {file} {HashOf(Path.Combine(folder, file))}");
        }
    }

    private static string HashOf(string path)
    {
        return File.Exists(path) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) : "absent";
    }
}