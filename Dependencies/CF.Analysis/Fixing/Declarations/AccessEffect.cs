using CF.CodeGeneration;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The sentences that say what a new access does to the program, for a value that does not keep it.
/// </summary>
internal static class AccessEffect
{
    private static string Public { get; } = "public";

    private static string Private { get; } = "private";

    /// <summary>The sentence for the declaration going from one access written to another.</summary>
    /// <param name="site">The facts of the place.</param>
    /// <param name="from">The access written now.</param>
    /// <param name="to">The access to write.</param>
    public static string Of(DeclarationSite site, AccessModifiers from, AccessModifiers to)
    {
        if(site.IsPartial)
            return OfPartOfPartial(site, from, to);

        var before = Effective(site, from);
        var after = Effective(site, to);
        var sentence = "This changes the access of the " + site.Type.Noun + " `" + site.Name + "` from " + before + " to " + after + ".";

        if(string.CompareOrdinal(after, Public) != 0 && string.CompareOrdinal(before, Private) != 0)
            return sentence + " Code that uses it from other files may stop compiling.";

        return sentence;
    }

    // One part of a partial declaration: the access is the one every part together has, so the others must agree.
    private static string OfPartOfPartial(DeclarationSite site, AccessModifiers from, AccessModifiers to)
    {
        var part = "one part of the " + site.Type.Noun + " `" + site.Name + "`";

        if(to != AccessModifiers.None)
            return "This writes `" + AccessValues.TextOf(to) + "` on " + part + ". A part in another file must not write another access.";

        return "This takes `" + AccessValues.TextOf(from) + "` away from " + part + ". Another part must still write it, or the " + site.Type.Noun + " " + BecomesText(site) + ".";
    }

    private static string BecomesText(DeclarationSite site)
    {
        if(DefaultAccess.TryFind(site, out var defaultAccess))
            return "becomes " + AccessValues.TextOf(defaultAccess);

        return "changes its access";
    }

    // The access a declaration has: the one written, or the default when none is written and the table has an answer.
    private static string Effective(DeclarationSite site, AccessModifiers written)
    {
        if(written != AccessModifiers.None)
            return AccessValues.TextOf(written);

        if(DefaultAccess.TryFind(site, out var defaultAccess))
            return AccessValues.TextOf(defaultAccess);

        return "the default access";
    }
}