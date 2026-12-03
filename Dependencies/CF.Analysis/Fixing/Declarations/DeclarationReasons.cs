using CF.Core.Code;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The sentences the writers of a declaration give when they leave a place as it is. A token or a piece of the code in a
/// sentence is shown as the other reasons of the fix show it.
/// </summary>
internal static class DeclarationReasons
{
    public static string ThisKindCannotBeFixed()
    {
        return "this kind of declaration cannot be fixed automatically";
    }

    public static string MemberOfInterface()
    {
        return "a member of an interface is left alone";
    }

    /// <summary>The declaration has a token the model has no member for.</summary>
    public static string CannotWriteBack(string token)
    {
        return "a fix cannot write " + RunReasons.Quoted(token) + " back";
    }

    /// <summary>The code has a token the writer of the model does not write.</summary>
    public static string WouldNotWrite(string token)
    {
        return "a fix would not write " + RunReasons.Quoted(token) + " back";
    }

    /// <summary>The writer of the model writes a token where the code has another.</summary>
    public static string WouldWrite(string written, string found)
    {
        return "a fix would write " + RunReasons.Quoted(written) + " where the code has " + RunReasons.Quoted(found);
    }

    /// <summary>The writer of the model writes a token the code does not have.</summary>
    public static string WouldWriteMore(string written)
    {
        return "a fix would write " + RunReasons.Quoted(written) + " that the code does not have";
    }

    public static string ChangesNothing(PropertyValue value)
    {
        return "writing " + RunReasons.Quoted(Shown(value)) + " would change nothing here";
    }

    public static string ChangesOther(PropertyValue value, string token)
    {
        return "writing " + RunReasons.Quoted(Shown(value)) + " would also change " + RunReasons.Quoted(token);
    }

    /// <summary>The language forbids a keyword at the place, on sight.</summary>
    public static string CannotBeWrittenHere(string keyword, string why)
    {
        return RunReasons.Quoted(keyword) + " cannot be written here: " + why;
    }

    /// <summary>The language forbids every access modifier at the place, on sight.</summary>
    public static string AccessCannotBeWrittenHere(string why)
    {
        return "an access modifier cannot be written here: " + why;
    }

    /// <summary>The language forbids the declaration to be without a keyword at the place, on sight.</summary>
    public static string CannotBeTakenAway(string keyword, string why)
    {
        return RunReasons.Quoted(keyword) + " cannot be taken away here: " + why;
    }

    public static string CommentBetweenModifiers()
    {
        return "a comment sits between the modifiers";
    }

    public static string NoPlaceForNewTokens()
    {
        return "the place for the new tokens cannot be found";
    }

    public static string DoesNotStartItsLine()
    {
        return "the declaration does not start its line";
    }

    public static string CommentDoesNotStartItsLine()
    {
        return "the documentation comment does not start its line";
    }

    public static string BlockComment()
    {
        return "the documentation comment is written between /** and */";
    }

    public static string CommentInTwoPieces()
    {
        return "the documentation comment is in two pieces: above the attributes and below them";
    }

    public static string CommentInTheType()
    {
        return "a comment sits inside the type the documentation describes";
    }

    public static string CommentIsNotXml()
    {
        return "the documentation comment is not well-formed XML";
    }

    public static string WouldTakeCommentAway()
    {
        return "a fix does not take a documentation comment away";
    }

    private static string Shown(PropertyValue value)
    {
        if(value.Type == PropertyValueType.Text)
            return value.Text;

        return value.ToString();
    }
}