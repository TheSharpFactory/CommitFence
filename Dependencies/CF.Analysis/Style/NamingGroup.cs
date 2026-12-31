using System;

namespace CF.Analysis.Style;

/// <summary>
/// The declarations a naming rule is for: the kinds and accessibilities it allows and the modifiers it requires, each a set
/// of bits.
/// </summary>
internal sealed class NamingGroup
{
    /// <summary>The bit of a required modifier that no declaration has: a group asking for it matches nothing.</summary>
    private static readonly int _unknownModifier = 1 << 30;

    private static readonly string[] _kindNames =
    {
        "namespace", "class", "struct", "interface", "enum", "property", "method", "field", "event", "delegate", "parameter",
        "type_parameter", "local", "local_function"
    };

    private static readonly string[] _accessNames =
    {
        "public", "internal", "private", "protected", "protected_internal", "private_protected", "local"
    };

    private static readonly string[] _modifierNames = { "abstract", "async", "const", "readonly", "static" };

    private static readonly int _const = Modifier("const");
    private static readonly int _static = Modifier("static");

    private readonly int _kinds;
    private readonly int _access;
    private readonly int _modifiers;

    private NamingGroup(int kinds, int access, int modifiers)
    {
        _kinds = kinds;
        _access = access;
        _modifiers = modifiers;
    }

    /// <summary>
    /// The bit of a kind of declaration.
    /// </summary>
    /// <param name="name">The kind as an .editorconfig writes it, such as "type_parameter".</param>
    /// <returns>One bit, or 0 when there is no such kind.</returns>
    public static int Kind(string name)
    {
        return BitOf(_kindNames, name);
    }

    /// <summary>
    /// The bit of an accessibility.
    /// </summary>
    /// <param name="name">The accessibility as an .editorconfig writes it, such as "protected_internal".</param>
    /// <returns>One bit, or 0 when there is no such accessibility.</returns>
    public static int Access(string name)
    {
        return BitOf(_accessNames, name);
    }

    /// <summary>
    /// The bit of a modifier.
    /// </summary>
    /// <param name="name">The modifier as an .editorconfig writes it, such as "readonly".</param>
    /// <returns>One bit, or 0 when there is no such modifier.</returns>
    public static int Modifier(string name)
    {
        return BitOf(_modifierNames, name);
    }

    /// <summary>
    /// Reads a group from the values of its three settings.
    /// </summary>
    /// <param name="kinds">The kinds, parted by commas. "*" or null, for a missing setting, allows all.</param>
    /// <param name="access">The accessibilities, as <paramref name="kinds" />.</param>
    /// <param name="modifiers">The modifiers, all of them required. Null or empty requires none.</param>
    /// <returns>The group. A name that is not known allows nothing, and as a modifier it cannot be met.</returns>
    public static NamingGroup Parse(string kinds, string access, string modifiers)
    {
        return new NamingGroup(ReadAllowed(_kindNames, kinds), ReadAllowed(_accessNames, access), ReadBits(_modifierNames, modifiers, _unknownModifier));
    }

    /// <summary>
    /// Whether a declaration is in the group.
    /// </summary>
    /// <param name="kind">The bit of its kind.</param>
    /// <param name="access">The bit of its accessibility.</param>
    /// <param name="modifiers">The bits of all its modifiers. A constant field has "static" as well, a constant local has not.</param>
    /// <returns>True when kind and accessibility are allowed and no required modifier is missing.</returns>
    public bool Matches(int kind, int access, int modifiers)
    {
        return (_kinds & kind) != 0 && (_access & access) != 0 && (modifiers & _modifiers) == _modifiers;
    }

    /// <summary>
    /// Whether the group comes before another one that has the same declaration: it requires more modifiers, or else allows
    /// fewer accessibilities, or else fewer kinds. Where neither set contains the other, the next one decides.
    /// </summary>
    /// <param name="other">The other group.</param>
    /// <returns>False as well when no set decides, so it can be false both ways round.</returns>
    public bool IsNarrowerThan(NamingGroup other)
    {
        var modifiers = ComparedModifiers();
        var otherModifiers = other.ComparedModifiers();

        if(IsPartOf(otherModifiers, modifiers))
            return true;

        if(IsPartOf(modifiers, otherModifiers))
            return false;

        if(IsPartOf(_access, other._access))
            return true;

        if(IsPartOf(other._access, _access))
            return false;

        return IsPartOf(_kinds, other._kinds);
    }

    /// <summary>
    /// The required modifiers as two groups are compared: "const" is narrower than "static", so it includes it here.
    /// </summary>
    private int ComparedModifiers()
    {
        return (_modifiers & _const) != 0 ? _modifiers | _static : _modifiers;
    }

    private static bool IsPartOf(int part, int whole)
    {
        return part != whole && (part & whole) == part;
    }

    private static int ReadAllowed(string[] names, string text)
    {
        if(text == null || text.AsSpan().Trim().SequenceEqual("*"))
            return (1 << names.Length) - 1;

        return ReadBits(names, text, 0);
    }

    private static int ReadBits(string[] names, string text, int unknown)
    {
        var bits = 0;
        var rest = text.AsSpan();

        while(rest.Length > 0)
        {
            var comma = rest.IndexOf(',');
            var name = (comma < 0 ? rest : rest.Slice(0, comma)).Trim();

            if(name.Length > 0)
            {
                var bit = BitOf(names, name);

                bits |= bit == 0 ? unknown : bit;
            }

            rest = comma < 0 ? ReadOnlySpan<char>.Empty : rest.Slice(comma + 1);
        }

        return bits;
    }

    private static int BitOf(string[] names, ReadOnlySpan<char> name)
    {
        for(var i = 0; i < names.Length; i++)
        {
            if(name.SequenceEqual(names[i]))
                return 1 << i;
        }

        return 0;
    }
}