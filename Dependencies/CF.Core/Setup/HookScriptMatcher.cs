using System;

namespace CF.Core.Setup;

/// <summary>Matches hook stop clauses, Git LFS commands, and active CommitFence review commands without regular expressions.</summary>
internal static class HookScriptMatcher
{
    public static bool MatchesStop(ReadOnlySpan<char> trailing)
    {
        var index = SkipSpaces(trailing, 0);

        if(!StartsWithAt(trailing, index, "||"))
            return false;

        index = SkipSpaces(trailing, index + 2);

        if(!StartsWithAt(trailing, index, "exit"))
            return false;

        var afterExit = index + 4;
        var afterSpaces = SkipSpaces(trailing, afterExit);

        if(afterSpaces == afterExit || !StartsWithAt(trailing, afterSpaces, "$?"))
            return false;

        var afterStatus = afterSpaces + 2;

        if(afterStatus == trailing.Length)
            return true;

        var commentStart = SkipSpaces(trailing, afterStatus);

        if(commentStart == afterStatus || commentStart >= trailing.Length || trailing[commentStart] != '#')
            return false;

        return trailing.Slice(commentStart).IndexOf('\n') < 0;
    }

    public static bool RunsGitLfs(ReadOnlySpan<char> line)
    {
        var active = StripComment(line).Trim();

        if(active.Length == 0)
            return false;

        var search = 0;

        while(search < active.Length)
        {
            var offset = active.Slice(search).IndexOf("git".AsSpan(), StringComparison.Ordinal);

            if(offset < 0)
                return false;

            var start = search + offset;

            if(MatchesGitLfsAt(active, start))
                return true;

            search = start + 3;
        }

        return false;
    }

    public static bool RunsCommitFenceForHook(ReadOnlySpan<char> line, HookKind kind)
    {
        var active = StripComment(line).Trim();

        if(active.Length == 0)
            return false;

        var hookName = kind == HookKind.PrePush ? "pre-push" : "pre-commit";
        var index = 0;

        while(index < active.Length)
        {
            if(SegmentRunsCommitFence(active, ref index, hookName))
                return true;
        }

        return false;
    }

    private static bool SegmentRunsCommitFence(ReadOnlySpan<char> active, ref int index, string hookName)
    {
        var hasInvoker = false;
        var sawReview = false;
        var expectHookValue = false;

        while(index < active.Length)
        {
            index = SkipSpaces(active, index);

            if(index >= active.Length)
                return false;

            if(IsCommandSeparator(active[index]))
            {
                index++;
                return false;
            }

            var tokenStart = index;

            index = ReadTokenEnd(active, index);
            var token = UnquoteToken(active.Slice(tokenStart, index - tokenStart));

            if(expectHookValue)
            {
                if(token.Equals(hookName.AsSpan(), StringComparison.Ordinal))
                    return true;

                expectHookValue = false;
                continue;
            }

            if(!hasInvoker)
            {
                hasInvoker = true;
                continue;
            }

            if(!sawReview)
            {
                if(token.Equals("review".AsSpan(), StringComparison.Ordinal))
                    sawReview = true;

                continue;
            }

            if(token.Equals("--hook".AsSpan(), StringComparison.Ordinal))
            {
                expectHookValue = true;
                continue;
            }

            if(MatchesHookAssignment(token, hookName))
                return true;
        }

        return false;
    }

    private static bool MatchesHookAssignment(ReadOnlySpan<char> token, string hookName)
    {
        if(!token.StartsWith("--hook=".AsSpan(), StringComparison.Ordinal))
            return false;

        var value = UnquoteToken(token.Slice(7));

        return value.Equals(hookName.AsSpan(), StringComparison.Ordinal);
    }

    private static bool MatchesGitLfsAt(ReadOnlySpan<char> text, int start)
    {
        if(start > 0 && IsGitPrefixChar(text[start - 1]))
            return false;

        var index = start + 3;

        if(StartsWithAt(text, index, "-lfs"))
            return MatchesExecutableEnd(text, index + 4);

        index = SkipOptionalExecutable(text, index);
        var afterSpace = SkipSpaces(text, index);

        if(afterSpace == index || afterSpace >= text.Length)
            return false;

        if(MatchesLfsToken(text, afterSpace))
            return true;

        if(text[afterSpace] != '-')
            return false;

        return MatchesLfsAfterFlags(text, afterSpace);
    }

    private static bool MatchesLfsAfterFlags(ReadOnlySpan<char> text, int start)
    {
        var index = start + 1;

        while(index < text.Length)
        {
            var character = text[index];

            if(IsFlagStop(character))
                return false;

            if(character == ' ' || character == '\t')
            {
                index = SkipSpaces(text, index);

                if(MatchesLfsToken(text, index))
                    return true;

                continue;
            }

            index++;
        }

        return false;
    }

    private static bool MatchesExecutableEnd(ReadOnlySpan<char> text, int index)
    {
        var end = SkipOptionalExecutable(text, index);

        return IsRightBoundary(text, end);
    }

    private static int SkipOptionalExecutable(ReadOnlySpan<char> text, int index)
    {
        if(StartsWithAt(text, index, ".exe"))
            index += 4;

        if(index < text.Length && (text[index] == '"' || text[index] == '\''))
            index++;

        return index;
    }

    private static bool MatchesLfsToken(ReadOnlySpan<char> text, int index)
    {
        if(index < text.Length && (text[index] == '"' || text[index] == '\''))
            index++;

        if(!StartsWithAt(text, index, "lfs"))
            return false;

        index += 3;

        if(index < text.Length && (text[index] == '"' || text[index] == '\''))
            index++;

        return IsRightBoundary(text, index);
    }

    private static ReadOnlySpan<char> StripComment(ReadOnlySpan<char> line)
    {
        var inSingle = false;
        var inDouble = false;
        var escaped = false;

        for(var i = 0; i < line.Length; i++)
        {
            var character = line[i];

            if(escaped)
            {
                escaped = false;
                continue;
            }

            if(character == '\\' && !inSingle)
            {
                escaped = true;
                continue;
            }

            if(character == '\'' && !inDouble)
            {
                inSingle = !inSingle;
                continue;
            }

            if(character == '"' && !inSingle)
            {
                inDouble = !inDouble;
                continue;
            }

            if(character == '#' && !inSingle && !inDouble && IsCommentBoundary(line, i))
                return line.Slice(0, i);
        }

        return line;
    }

    private static int ReadTokenEnd(ReadOnlySpan<char> text, int start)
    {
        var inSingle = false;
        var inDouble = false;
        var escaped = false;
        var index = start;

        while(index < text.Length)
        {
            var character = text[index];

            if(escaped)
            {
                escaped = false;
                index++;
                continue;
            }

            if(character == '\\' && !inSingle)
            {
                escaped = true;
                index++;
                continue;
            }

            if(character == '\'' && !inDouble)
            {
                inSingle = !inSingle;
                index++;
                continue;
            }

            if(character == '"' && !inSingle)
            {
                inDouble = !inDouble;
                index++;
                continue;
            }

            if(!inSingle && !inDouble && (character == ' ' || character == '\t' || IsCommandSeparator(character)))
                break;

            index++;
        }

        return index;
    }

    private static ReadOnlySpan<char> UnquoteToken(ReadOnlySpan<char> token)
    {
        if(token.Length >= 2)
        {
            var first = token[0];
            var last = token[token.Length - 1];

            if((first == '"' && last == '"') || (first == '\'' && last == '\''))
                return token.Slice(1, token.Length - 2);
        }

        return token;
    }

    private static int SkipSpaces(ReadOnlySpan<char> text, int index)
    {
        while(index < text.Length && (text[index] == ' ' || text[index] == '\t'))
        {
            index++;
        }

        return index;
    }

    private static bool StartsWithAt(ReadOnlySpan<char> text, int index, string value)
    {
        if(index < 0 || index > text.Length)
            return false;

        return text.Slice(index).StartsWith(value.AsSpan(), StringComparison.Ordinal);
    }

    private static bool IsCommentBoundary(ReadOnlySpan<char> line, int index)
    {
        if(index == 0)
            return true;

        var previous = line[index - 1];

        return previous == ' ' || previous == '\t' || IsCommandSeparator(previous);
    }

    private static bool IsCommandSeparator(char character)
    {
        return character == ';' || character == '&' || character == '|' || character == '(' || character == ')';
    }

    private static bool IsGitPrefixChar(char character)
    {
        return char.IsLetterOrDigit(character) || character == '_' || character == '.' || character == '-';
    }

    private static bool IsFlagStop(char character)
    {
        return character == ';' || character == '&' || character == '|' || character == '<' || character == '>'
            || character == '\r' || character == '\n';
    }

    private static bool IsRightBoundary(ReadOnlySpan<char> text, int index)
    {
        if(index >= text.Length)
            return true;

        var character = text[index];

        return char.IsWhiteSpace(character) || character == ';' || character == '&'
            || character == '|' || character == '(' || character == ')'
            || character == '<' || character == '>';
    }
}