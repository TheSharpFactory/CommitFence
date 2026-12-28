using System;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;

namespace CF.Analysis.Facts;

/// <summary>
/// One use of a file before its text is made: the member that uses, if any, and what it uses.
/// </summary>
internal readonly struct UseKey : IEquatable<UseKey>
{
    private readonly ISymbol _enclosing;
    private readonly UseTarget _target;

    public UseKey(ISymbol enclosing, UseTarget target)
    {
        _enclosing = enclosing;
        _target = target;
    }

    public bool Equals(UseKey other)
    {
        return ReferenceEquals(_target, other._target) && SymbolEqualityComparer.Default.Equals(_enclosing, other._enclosing);
    }

    public override bool Equals(object obj)
    {
        return obj is UseKey other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(SymbolEqualityComparer.Default.GetHashCode(_enclosing), RuntimeHelpers.GetHashCode(_target));
    }
}