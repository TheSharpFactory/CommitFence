using System;

namespace CF.App.Rules;

/// <summary>
/// The two parts of a rule's id as the list draws them: the letters it starts with, and what follows them (TEAM and 004).
/// </summary>
internal sealed class RuleIdSplit
{
    public RuleIdSplit(string id)
    {
        var letters = 0;

        while(letters < id.Length && char.IsLetter(id[letters]))
        {
            letters++;
        }

        Family = id.AsSpan(0, letters).ToString();
        Number = id.AsSpan(letters).ToString();
    }

    public string Family { get; }

    public string Number { get; }
}