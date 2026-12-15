using System;
using CF.Core.Setup;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// How Doctor reads <c>lefthook.yml</c> for settings that override it and for other commands that take standard input.
/// </summary>
public sealed class LefthookAdviceTests
{
    /// <summary>
    /// A line that starts at column zero with <c>extends:</c> or <c>remotes:</c> overrides the configuration.
    /// </summary>
    /// <param name="config">The configuration.</param>
    [Theory]
    [InlineData("extends:\n  - shared.yml\n")]
    [InlineData("pre-push:\n  commands: {}\nremotes:\n  - git_url: x\n")]
    [InlineData("pre-push:\r\n  commands: {}\r\nextends:\r\n  - shared.yml\r\n")]
    [InlineData("remotes: []")]
    public void FindsAnOverrideAtColumnZero(string config)
    {
        var found = LefthookAdvice.HasOverrides(config);

        Assert.True(found);
    }

    /// <summary>
    /// An indented key, a comment, a longer key, or the word inside a value overrides nothing.
    /// </summary>
    /// <param name="config">The configuration.</param>
    [Theory]
    [InlineData("pre-push:\n  extends: x\n")]
    [InlineData("# extends: shared.yml\n")]
    [InlineData("extends_more: x\r\nremotes_list: y\r\n")]
    [InlineData("pre-push:\n  run: 'remotes: x'\n")]
    [InlineData("extends : x\n")]
    [InlineData("")]
    public void IgnoresAnythingElseThatMentionsAnOverride(string config)
    {
        var found = LefthookAdvice.HasOverrides(config);

        Assert.False(found);
    }

    /// <summary>
    /// A <c>use_stdin</c> key in a block, a list item or a flow mapping, plain or quoted, is another command's.
    /// </summary>
    /// <param name="config">The configuration.</param>
    [Theory]
    [InlineData("      use_stdin: true\n")]
    [InlineData("pre-push:\r\n  commands:\r\n    input:\r\n      use_stdin: true\r\n")]
    [InlineData("      'use_stdin': true\n")]
    [InlineData("      \"use_stdin\": true\n")]
    [InlineData("\tuse_stdin\t: true")]
    [InlineData("  jobs:\n    - use_stdin: true\n")]
    [InlineData("    input: {run: cat, use_stdin: true}\n")]
    [InlineData("    input: {use_stdin: true}\n")]
    [InlineData("    input: {run: cat,'use_stdin': true}\r\n")]
    [InlineData("    input: {run: 'it''s', use_stdin: true}\n")]
    [InlineData("    input: {run: \"say \\\"hi\\\"\", \"use_stdin\": true}\n")]
    [InlineData("      run: cat # note\r\n      use_stdin: true\r\n")]
    public void FindsAnotherCommandWithStandardInput(string config)
    {
        var found = LefthookAdvice.HasOtherStdin(config, false);

        Assert.True(found);
    }

    /// <summary>
    /// Comments, quoted values and keys that only contain <c>use_stdin</c> are not keys.
    /// </summary>
    /// <param name="config">The configuration.</param>
    [Theory]
    [InlineData("# use_stdin: true\n")]
    [InlineData("      run: cat # use_stdin: true\r\n")]
    [InlineData("      run: cat #, use_stdin: true\n")]
    [InlineData("      run: 'echo {use_stdin: true}'\n")]
    [InlineData("      run: \"echo {use_stdin: true}\"\n")]
    [InlineData("      run: 'it''s, use_stdin: x'\n")]
    [InlineData("      run: \"a \\\", use_stdin: x\"\n")]
    [InlineData("      use_stdin_more: true\n")]
    [InlineData("      my_use_stdin: true\n")]
    [InlineData("      run: use_stdin: true\n")]
    [InlineData("      'use_stdin\": true\n")]
    [InlineData("    test: {run: 'echo {use_stdin: true}'} # {use_stdin: true}\r\n")]
    public void IgnoresCommentsQuotedValuesAndLookalikes(string config)
    {
        var found = LefthookAdvice.HasOtherStdin(config, false);

        Assert.False(found);
    }

    /// <summary>
    /// CommitFence's own entry may hold one <c>use_stdin</c> key; a second one belongs to another command.
    /// </summary>
    [Fact]
    public void AllowsOnlyTheEntrysOwnKey()
    {
        var entry = LefthookAdvice.Entry(HookKind.PrePush).Replace("\n", "\r\n", StringComparison.Ordinal);
        var withInput = entry + "\r\n    input: {run: cat, use_stdin: true}\r\n";

        var entryOnly = LefthookAdvice.HasOtherStdin(entry, true);
        var withOther = LefthookAdvice.HasOtherStdin(withInput, true);
        var withoutEntry = LefthookAdvice.HasOtherStdin(entry, false);

        Assert.False(entryOnly);
        Assert.True(withOther);
        Assert.True(withoutEntry);
    }
}