using System.Collections.Generic;
using CF.CodeGeneration;
using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// A word of the catalog that is written through the artifact model: the property it stands for, the values it can give at a
/// place, how it sets the object of the model, the keywords it stands for, and what it says when it changes the program. A new
/// word is a new class of this kind, listed in <see cref="DeclarationWriters" />; the mechanism that reads, proves and places
/// the change is the same for every word.
/// </summary>
internal interface IDeclarationWord
{
    /// <summary>The property of the catalog the word writes.</summary>
    string Property { get; }

    /// <summary>
    /// Whether a value of the word is dropped when the modifiers it leaves are forbidden on sight by the language, with the
    /// reason. Every word that writes an access or a modifier asks for it, because an access can be the one thing that makes a
    /// modifier forbidden; a word that writes neither has no need of it.
    /// </summary>
    bool ChecksOnSight
    {
        get
        {
            return false;
        }
    }

    /// <summary>
    /// Whether giving one of the values writes an access modifier: where the language allows none, the place is then left alone
    /// with why. A word that writes no access never does.
    /// </summary>
    /// <param name="values">The values a rule names, or the one value to write; none when the rule names no value.</param>
    bool WritesAccess(IReadOnlyList<PropertyValue> values)
    {
        return false;
    }

    /// <summary>The values the word could give at some place, with no code at hand.</summary>
    IReadOnlyList<PropertyValue> Values { get; }

    /// <summary>Whether the declarations of this kind have the word.</summary>
    /// <param name="kind">The kind of object of the model the declaration is read into.</param>
    bool AppliesTo(ArtifactKind kind);

    /// <summary>The values the word can give at the place, in its own order, each marked as keeping the program or changing it.</summary>
    /// <param name="site">The facts of the place.</param>
    IReadOnlyList<ReachableValue> ValuesAt(DeclarationSite site);

    /// <summary>Sets the member of the object that stands for the word.</summary>
    /// <param name="declaration">The object.</param>
    /// <param name="value">One of the values the word reached at the place.</param>
    void Set(DeclarationBase declaration, PropertyValue value);

    /// <summary>Whether the keyword is one the word stands for: a token of the head may change only if it is.</summary>
    /// <param name="keyword">The text of a token.</param>
    bool StandsFor(string keyword);

    /// <summary>The sentence that says what the value does to the program; nothing when the value keeps it.</summary>
    /// <param name="site">The facts of the place.</param>
    /// <param name="value">The value.</param>
    string EffectOf(DeclarationSite site, PropertyValue value);
}