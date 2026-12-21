using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CF.Core.Ports;

namespace CF.Core.Setup;

/// <summary>Reads hooks and plans edits without executing their contents.</summary>
internal sealed class HookScript
{
    private static string GitLfsReason { get; } = "This hook also runs Git LFS, which reads the same input as CommitFence, so CommitFence does not change it.";
    private static string ExistingReviewReason { get; } = "This hook already appears to run CommitFence in a different form, so CommitFence leaves it to you.";
    private static string OutsideReason { get; } = "This hooks folder is outside the repository, so CommitFence leaves it to you.";
    private static string WrapperReason { get; } = "The active hook is not a recognised Husky dispatcher, so CommitFence leaves it to you.";
    private static string LinkedReason { get; } = "The hook path goes through a link, so CommitFence leaves it to you.";
    private static string HuskyDispatcher { get; } = ". \"$(dirname \"$0\")/h\"";
    private static readonly UTF8Encoding _utf8 = new UTF8Encoding(false, true);
    private static readonly string[] _shells = new string[] { "#!/bin/sh", "#!/usr/bin/env sh", "#!/bin/bash", "#!/usr/bin/env bash" };
    private static readonly string[] _huskySources = new string[] { """. "$(dirname "$0")/_/husky.sh" """.TrimEnd(), """. "$(dirname "$0")/husky.sh" """.TrimEnd() };

    private readonly IDoctorGit _git;
    private readonly IFileSystem _files;

    public HookScript(IDoctorGit git, IFileSystem files)
    {
        _git = git;
        _files = files;
    }

    public HookEdit Inspect(RepositoryLocation repository, HookKind kind)
    {
        var hook = kind == HookKind.PrePush ? "pre-push" : "pre-commit";
        var active = _git.FindHook(repository, hook);
        var huskyFolder = Path.GetFullPath(Path.Combine(repository.WorkFolder, ".husky"));
        var isWrapperPath = SamePath(active, Path.Combine(huskyFolder, "_", hook));
        var reason = ManualReason(repository, active);
        var followsWrapper = isWrapperPath && reason == null && IsHuskyWrapper(active);
        var path = followsWrapper ? Path.Combine(huskyFolder, hook) : active;
        var husky = followsWrapper || SamePath(path, Path.Combine(huskyFolder, hook));
        var shown = Path.GetRelativePath(repository.WorkFolder, path).Replace('\\', '/');

        if(followsWrapper)
        {
            reason = ManualReason(repository, path);
        }
        else if(isWrapperPath)
        {
            if(reason == null)
                reason = WrapperReason;
        }

        var edit = new HookEdit(path, kind)
        {
            GitPath = active,
            ShownPath = shown,
            IsHusky = husky,
            ManualReason = reason
        };

        if(_files.IsLink(path))
            return edit;

        if(!_files.FileExists(path))
        {
            if(reason == null && (husky || _git.ReadHookSetting(repository, "core.hooksPath") == null))
            {
                var prefix = husky ? string.Empty : "#!/bin/sh\n";

                return edit with { Updated = prefix + HookLine.For(kind) + "\n", InsertionLine = husky ? 1 : 2 };
            }

            return edit;
        }

        var original = ReadBytes(path);

        edit = edit with { Original = original };

        try
        {
            return PlanExisting(edit, _utf8.GetString(original));
        }
        catch(DecoderFallbackException)
        {
            return edit;
        }
    }

    private string ManualReason(RepositoryLocation repository, string path)
    {
        var root = IsInside(repository.WorkFolder, path) ? repository.WorkFolder : repository.GitDirectory;

        if(!IsInside(root, path))
            return OutsideReason;

        for(var entry = path; !SamePath(entry, root); entry = Path.GetDirectoryName(entry))
        {
            if(_files.IsLink(entry))
                return LinkedReason;
        }

        return null;
    }

    private static bool IsInside(string folder, string path)
    {
        var relative = Path.GetRelativePath(folder, path);

        return relative != "." && relative != ".." && !Path.IsPathRooted(relative)
            && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private bool IsHuskyWrapper(string path)
    {
        if(!_files.FileExists(path))
            return false;

        try
        {
            var lines = DoctorExcerpt.ReadLines(_utf8.GetString(ReadBytes(path)));

            if(lines.Count == 0 || Array.IndexOf(_shells, lines[0]) < 0)
                return false;

            var command = FindLine(lines, IsCommand);

            if(command < 0 || FindLine(lines, IsCommand, command + 1) >= 0)
                return false;

            var source = lines[command].Trim();

            return source == HuskyDispatcher || source == _huskySources[1];
        }
        catch(DecoderFallbackException)
        {
            return false;
        }
    }

    private byte[] ReadBytes(string path)
    {
        using(var file = _files.OpenRead(path))
        {
            using(var buffer = new MemoryStream())
            {
                file.CopyTo(buffer);
                return buffer.ToArray();
            }
        }
    }

    private static HookEdit PlanExisting(HookEdit edit, string original)
    {
        var mark = original.StartsWith('\uFEFF') ? 1 : 0;
        var text = WithoutMark(original, mark);
        var lines = DoctorExcerpt.ReadLines(text);
        var review = FindReviewLine(lines, edit.Kind);
        var continued = text.Replace("\\\r\n", "", StringComparison.Ordinal).Replace("\\\n", "", StringComparison.Ordinal);
        var continuedLines = DoctorExcerpt.ReadLines(continued);
        var runsLfs = FindGitLfsLine(continuedLines) >= 0;

        edit = edit with { Lines = lines, ReviewIndex = review, Manager = ManagerOf(lines), RunsGitLfs = runsLfs };

        if(runsLfs)
            edit = edit with { ManualReason = GitLfsReason };

        if(review >= 0 || edit.ManualReason != null || edit.Manager != null || original.AsSpan().ContainsAny("\0\u0085\u2028\u2029\f") || mark != 0)
            return edit;

        return PlanInsertion(edit, original, continuedLines);
    }

    private static HookEdit PlanInsertion(HookEdit edit, string original, IReadOnlyList<string> continuedLines)
    {
        var lines = edit.Lines;
        var hasShell = lines.Count > 0 && Array.IndexOf(_shells, lines[0]) >= 0;
        var first = FindLine(lines, IsCommand);
        var hasHuskySource = first >= 0 && hasShell && Array.IndexOf(_huskySources, lines[first].Trim()) >= 0;

        if(!hasHuskySource && first >= 0 && lines[first].Contains("husky.sh", StringComparison.Ordinal))
            return edit;

        var hasOtherShebang = lines.Count > 0 && lines[0].StartsWith("#!", StringComparison.Ordinal) && !hasShell;

        if(hasOtherShebang || (!hasShell && !edit.IsHusky))
            return edit;

        if(hasHuskySource)
        {
            edit = edit with { IsHusky = true };
            first = FindLine(lines, IsCommand, first + 1);
        }

        if(HasHuskyDispatcher(lines))
            return edit;

        if(FindAmbiguousReviewLine(continuedLines, edit.Kind) >= 0)
            return edit with { ManualReason = ExistingReviewReason };

        return Insert(edit, original, first < 0 ? lines.Count : first);
    }

    private static string WithoutMark(string original, int mark)
    {
        if(mark == 0)
            return original;

        return original.AsSpan(mark).ToString();
    }

    private static int FindReviewLine(IReadOnlyList<string> lines, HookKind kind)
    {
        for(var i = 0; i < lines.Count; i++)
        {
            if(ArgumentsEnd(lines[i].Trim(), kind) > 0)
                return i;
        }

        return -1;
    }

    private static int FindGitLfsLine(IReadOnlyList<string> lines)
    {
        for(var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].Trim();

            if(IsCommand(line) && HookScriptMatcher.RunsGitLfs(line.AsSpan()))
                return i;
        }

        return -1;
    }

    private static int FindAmbiguousReviewLine(IReadOnlyList<string> lines, HookKind kind)
    {
        for(var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].Trim();

            if(IsCommand(line) && HookScriptMatcher.RunsCommitFenceForHook(line.AsSpan(), kind))
                return i;
        }

        return -1;
    }

    private static bool HasHuskyDispatcher(IReadOnlyList<string> lines)
    {
        foreach(var line in lines)
        {
            if(string.CompareOrdinal(line.Trim(), HuskyDispatcher) == 0)
                return true;
        }

        return false;
    }

    private static HookEdit Insert(HookEdit edit, string original, int index)
    {
        var offset = 0;

        for(var i = 0; i < index; i++)
        {
            offset += edit.Lines[i].Length;

            if(offset == original.Length)
                break;

            offset += original.AsSpan(offset).StartsWith("\r\n", StringComparison.Ordinal) ? 2 : 1;
        }

        var separator = EndsWithoutLineBreak(original, offset) ? "\n" : string.Empty;
        var updated = original.Insert(offset, separator + HookLine.For(edit.Kind) + "\n");

        return edit with { Updated = updated, InsertionLine = index + 1 };
    }

    private static bool EndsWithoutLineBreak(string original, int offset)
    {
        if(offset == 0)
            return false;

        var previous = original[offset - 1];

        return previous != '\n' && previous != '\r';
    }

    public void Write(HookEdit edit)
    {
        if(edit.Updated == null)
            throw new InvalidOperationException("There is no hook edit to write.");

        if(edit.Original == null)
            _files.CreateFolder(Path.GetDirectoryName(edit.Path));

        _files.WriteHook(edit.Path, edit.Original, _utf8.GetBytes(edit.Updated));
    }

    public static bool StopsHook(string line, int argumentsEnd)
    {
        return argumentsEnd > 0 && argumentsEnd <= line.Length && HookScriptMatcher.MatchesStop(line.AsSpan(argumentsEnd));
    }

    public static int ArgumentsEnd(string line, HookKind kind)
    {
        var command = kind == HookKind.PrePush ? HookLine.PrePushCommand : HookLine.PreCommitCommand;

        if(line.StartsWith(command, StringComparison.Ordinal))
        {
            var endsArguments = line.Length == command.Length || " \t;&|<>".Contains(line[command.Length], StringComparison.Ordinal);

            if(endsArguments)
                return command.Length;
        }

        return 0;
    }

    public static int FirstCommand(IReadOnlyList<string> lines)
    {
        var first = FindLine(lines, IsCommand);

        return first >= 0 && Array.IndexOf(_huskySources, lines[first].Trim()) >= 0
            ? FindLine(lines, IsCommand, first + 1) : first;
    }

    private static bool IsCommand(string line)
    {
        return line.Length != 0 && !line.StartsWith('#');
    }

    private static int FindLine(IReadOnlyList<string> lines, Func<string, bool> matches, int start = 0)
    {
        for(var index = start; index < lines.Count; index++)
        {
            if(matches(lines[index].Trim()))
                return index;
        }

        return -1;
    }

    private static string ManagerOf(IReadOnlyList<string> lines)
    {
        foreach(var line in lines)
        {
            var text = line.Trim();

            if(text.Contains("lefthook", StringComparison.OrdinalIgnoreCase))
                return "lefthook";

            if(text.Contains("Generated by pre-commit", StringComparison.OrdinalIgnoreCase) || text.Contains("PRE_COMMIT_HOME", StringComparison.Ordinal))
                return "pre-commit";

            if(text.Contains("husky-run", StringComparison.OrdinalIgnoreCase) || text.Contains("husky > pre-", StringComparison.OrdinalIgnoreCase))
                return "husky";

            if(text.Contains("overcommit", StringComparison.OrdinalIgnoreCase))
                return "overcommit";
        }

        return null;
    }

    private static bool SamePath(string left, string right)
    {
        return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }
}