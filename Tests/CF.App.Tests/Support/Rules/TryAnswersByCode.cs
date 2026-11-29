using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using CF.App.Rules;

namespace CF.App.Tests.Support.Rules;

/// <summary>
/// A try of the rule that answers each code with the answer the test set for exactly that code.
/// </summary>
internal sealed class TryAnswersByCode
{
    private readonly FrozenDictionary<string, TryAnswer> _answers;

    public TryAnswersByCode(Dictionary<string, TryAnswer> answers)
    {
        _answers = answers.ToFrozenDictionary(StringComparer.Ordinal);
    }

    public TryAnswer Answer(string code)
    {
        return _answers[code];
    }
}