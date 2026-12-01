using CF.CodeGeneration;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The access the language gives a declaration that writes none, for the plain cases only: a member declared directly in a
/// class or a struct is private; a type declared directly in a namespace or in the file is internal; a type declared inside a
/// class or a struct is private. Anywhere else the table has no answer.
/// </summary>
internal static class DefaultAccess
{
    /// <summary>The access of the declaration when it writes none.</summary>
    /// <param name="site">The facts of the place.</param>
    /// <param name="access">The default access, when the table has an answer.</param>
    /// <returns>True when the table has an answer for the place.</returns>
    public static bool TryFind(DeclarationSite site, out AccessModifiers access)
    {
        access = AccessModifiers.None;

        if(site.IsTopLevelType)
        {
            access = AccessModifiers.Internal;

            return true;
        }

        if(site.Node.Parent is ClassDeclarationSyntax || site.Node.Parent is StructDeclarationSyntax)
        {
            access = AccessModifiers.Private;

            return true;
        }

        return false;
    }

    /// <summary>
    /// Whether the program does the same when the access written changes: the access stays the same when a written default
    /// is taken away or the default is written where none is. A declaration that is itself partial never keeps it, and neither
    /// does a place the table has no answer for.
    /// </summary>
    /// <param name="site">The facts of the place.</param>
    /// <param name="from">The access written now.</param>
    /// <param name="to">The access to write.</param>
    public static bool Keeps(DeclarationSite site, AccessModifiers from, AccessModifiers to)
    {
        if(site.IsPartial || !TryFind(site, out var defaultAccess))
            return false;

        return Effective(from, defaultAccess) == Effective(to, defaultAccess);
    }

    private static AccessModifiers Effective(AccessModifiers written, AccessModifiers defaultAccess)
    {
        if(written == AccessModifiers.None)
            return defaultAccess;

        return written;
    }
}