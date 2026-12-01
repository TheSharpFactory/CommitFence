using System.Collections.Generic;
using CF.CodeGeneration;
using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The texts the writer of the model gives for a declaration when exactly one of the members that stand for modifiers is changed
/// to another of its values. A change whose text differs from the current one in more than the keywords of that member, as when
/// the writer drops every modifier of a partial method, is not one of them.
/// </summary>
internal sealed class ModifierCandidates
{
    private readonly DeclarationSite _site;
    private readonly List<string> _current;
    private readonly List<string> _texts = new List<string>();
    private readonly List<ReachableValue> _values = new List<ReachableValue>();

    private ModifierCandidates(DeclarationSite site)
    {
        _site = site;

        var text = ModifierTexts.Of(site.Type, site.Model);

        _current = ModifierTexts.WordsOf(text);
        _texts.Add(text);
    }

    private static InheritanceModifiers[] InheritanceValues { get; } =
    {
        InheritanceModifiers.None,
        InheritanceModifiers.Abstract,
        InheritanceModifiers.Sealed,
        InheritanceModifiers.Virtual,
        InheritanceModifiers.Override,
        InheritanceModifiers.New
    };

    /// <summary>Every text, once, with the member changes in the order access, static, readonly, inheritance and partial.</summary>
    /// <param name="site">The facts of the place.</param>
    public static List<ReachableValue> At(DeclarationSite site)
    {
        var candidates = new ModifierCandidates(site);

        candidates.AddAccess();
        candidates.AddStatic();
        candidates.AddReadonly();
        candidates.AddInheritance();
        candidates.AddPartial();

        return candidates._values;
    }

    private ComplexDeclarationBase Fresh()
    {
        return (ComplexDeclarationBase)_site.Type.Read(_site.Node).Model;
    }

    private void AddAccess()
    {
        foreach(var access in AccessValues.AllModifiers)
        {
            if(access == _site.Model.AccessModifier || !AccessValues.IsAllowedAt(_site, access))
                continue;

            var fresh = Fresh();

            fresh.AccessModifier = access;
            Offer(fresh, ModifierMember.Access);
        }
    }

    private void AddStatic()
    {
        var fresh = Fresh();

        fresh.IsStatic = !fresh.IsStatic;
        Offer(fresh, ModifierMember.Static);
    }

    private void AddReadonly()
    {
        var field = Fresh() as FieldDeclaration;

        if(field == null)
            return;

        field.IsReadonly = !field.IsReadonly;
        Offer(field, ModifierMember.Readonly);
    }

    private void AddInheritance()
    {
        foreach(var inheritance in InheritanceValues)
        {
            var fresh = Fresh();

            if(inheritance == fresh.InheritanceModifier)
                continue;

            fresh.InheritanceModifier = inheritance;
            Offer(fresh, ModifierMember.Inheritance);
        }
    }

    private void AddPartial()
    {
        var fresh = Fresh();

        fresh.IsPartial = !fresh.IsPartial;
        Offer(fresh, ModifierMember.Partial);
    }

    private void Offer(DeclarationBase fresh, ModifierMember member)
    {
        var text = ModifierTexts.Of(_site.Type, fresh);

        if(_texts.Contains(text) || !DiffersOnlyIn(member, ModifierTexts.WordsOf(text)))
            return;

        _texts.Add(text);
        _values.Add(new ReachableValue(PropertyValue.FromText(text), KeepsProgram(fresh, member)));
    }

    // Only an access that is the default of the place, written or taken away, leaves the program as it is.
    private bool KeepsProgram(DeclarationBase fresh, ModifierMember member)
    {
        return member == ModifierMember.Access && DefaultAccess.Keeps(_site, _site.Model.AccessModifier, fresh.AccessModifier);
    }

    // The keywords that are in one text and not in the other, each counted once, all belong to the member that was changed.
    private bool DiffersOnlyIn(ModifierMember member, List<string> after)
    {
        var rest = new List<string>(after);

        foreach(var word in _current)
        {
            if(!rest.Remove(word) && !Belongs(member, word))
                return false;
        }

        foreach(var word in rest)
        {
            if(!Belongs(member, word))
                return false;
        }

        return true;
    }

    private static bool Belongs(ModifierMember member, string word)
    {
        switch(member)
        {
            case ModifierMember.Access:
                return ModifierKeywords.IsAccess(word);
            case ModifierMember.Static:
                return string.CompareOrdinal(word, ModifierKeywords.Static) == 0;
            case ModifierMember.Readonly:
                return string.CompareOrdinal(word, ModifierKeywords.Readonly) == 0;
            case ModifierMember.Inheritance:
                return ModifierKeywords.IsInheritance(word);
            default:
                return string.CompareOrdinal(word, ModifierKeywords.Partial) == 0;
        }
    }
}