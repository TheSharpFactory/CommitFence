using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// Gives one value to the word of a declaration whose head is proven: the object is read again, the word sets it, the model
/// writes it again, and only what differs from the proven text becomes a change of the file.
/// </summary>
internal static class DeclarationTrial
{
    /// <summary>What writing the value does: the change to the text with the tokens it adds and removes, or why it is not written.</summary>
    /// <param name="head">The head of the declaration, proven.</param>
    /// <param name="word">The word.</param>
    /// <param name="value">The value to give it.</param>
    public static WriteResult Try(DeclarationHead head, IDeclarationWord word, PropertyValue value)
    {
        var fresh = head.Type.Read(head.Node).Model;

        word.Set(fresh, value);

        var after = HeadTokens.OfModel(head.Type, fresh, out var writesTail);
        var change = HeadChange.Between(head.Written, after, word, value);

        if(change.Reason != null)
            return WriteResult.Refused(change.Reason);

        var site = new DeclarationSite(head.Type, head.Node, head.Model);
        var forbidden = ForbiddenOnSight(head, site, word, after);

        if(forbidden != null)
            return WriteResult.Refused(forbidden);

        // The token the writer adds after the head stays as the code has it: a value that would make the writer add it or leave it
        // out, as a partial method written with a semicolon and one with a body, would also change that token.
        if(writesTail != head.WritesTail)
            return WriteResult.Refused(DeclarationReasons.ChangesOther(value, head.Type.TailText));

        var edit = HeadEdits.Of(head.Found, head.Layout, change, out var reason);

        if(edit == null)
            return WriteResult.Refused(reason);

        var edits = new List<TextEdit> { edit };

        return WriteResult.Written(edits, TextsOf(change.Added), RemovedTexts(head, change), word.EffectOf(site, value));
    }

    // A word that asks for it drops the value when the language forbids the modifiers it leaves, with the reason.
    private static string ForbiddenOnSight(DeclarationHead head, DeclarationSite site, IDeclarationWord word, IReadOnlyList<HeadToken> after)
    {
        if(!word.ChecksOnSight)
            return null;

        return OnSight.NewProblem(site, head.Written, after);
    }

    private static List<string> TextsOf(IReadOnlyList<HeadToken> tokens)
    {
        var texts = new List<string>();

        foreach(var token in tokens)
        {
            texts.Add(token.Text);
        }

        return texts;
    }

    private static List<string> RemovedTexts(DeclarationHead head, HeadChange change)
    {
        var texts = new List<string>();

        for(var i = 0; i < change.RemovedCount; i++)
        {
            texts.Add(head.Found[change.Start + i].Text);
        }

        return texts;
    }
}