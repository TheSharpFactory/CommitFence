using System;

namespace CF.App.Rules;

/// <summary>
/// What the heading of a group of rules is made of: the group, its name, its note, how a screen reader names where its rules
/// come from, what is told when it changes, and how its file is opened.
/// </summary>
internal sealed class GroupHeadingParts
{
    public GroupSource Source { get; init; }

    public string Name { get; init; }

    public string Note { get; init; }

    public string SpokenSource { get; init; }

    public Action Changed { get; init; }

    public Action OpenFile { get; init; }
}