using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// One condition of a rule, kept as its property, its comparison, its form and each of its values on its own.
/// </summary>
internal sealed class ConditionSignature : IEquatable<ConditionSignature>
{
    private readonly string _propertyName;
    private readonly Comparison _comparison;
    private readonly bool _isList;
    private readonly IReadOnlyList<string> _values;

    public ConditionSignature(string propertyName, Comparison comparison, bool isList, IReadOnlyList<string> values)
    {
        _propertyName = propertyName;
        _comparison = comparison;
        _isList = isList;
        _values = values;
    }

    public bool Equals(ConditionSignature other)
    {
        return other != null && _propertyName == other._propertyName && _comparison == other._comparison && _isList == other._isList && _values.SequenceEqual(other._values);
    }

    public override bool Equals(object obj)
    {
        return Equals(obj as ConditionSignature);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(_propertyName, _comparison, _isList, _values.Count);
    }
}