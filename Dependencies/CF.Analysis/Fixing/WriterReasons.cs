namespace CF.Analysis.Fixing;

/// <summary>
/// The sentences the writers give when they leave a place as it is.
/// </summary>
internal static class WriterReasons
{
    public static string StatementDoesNotStartItsLine()
    {
        return "the statement does not start its line";
    }

    public static string NoEmptyLineToTakeAway()
    {
        return "the statement has no empty line before it";
    }

    public static string BodyIsNotOneStatement()
    {
        return "the body is not one statement";
    }

    public static string AlreadyHasTheValue()
    {
        return "the place already has this value";
    }

    public static string BracesCannotBeTakenAway(string why)
    {
        return "the braces cannot be taken away here: " + why;
    }

    public static string BodyIsDeclaration()
    {
        return "a declaration cannot be the body without braces";
    }

    public static string BodyIsLabeled()
    {
        return "a labeled statement cannot be the body without braces";
    }

    public static string BodyIsLocalFunction()
    {
        return "a local function cannot be the body without braces";
    }

    public static string ElseWouldChangeOwner()
    {
        return "an else that follows would belong to the if inside";
    }

    public static string CommentBesideBraces()
    {
        return "a comment sits beside the braces";
    }

    public static string BodyIsIfInElse()
    {
        return "the one statement is an if, and the else would become an else if";
    }

    public static string NoElseToWrite()
    {
        return "the if statement has no else";
    }

    public static string ElseIsAnElseIf()
    {
        return "the else holds an if statement, which makes it an else if";
    }

    public static string FileHasNoLineEnding()
    {
        return "the file has no line ending";
    }

    public static string StringSpansLines()
    {
        return "a string of the file spans lines";
    }

    public static string CommentHoldsOtherLineSeparator()
    {
        return "a comment of the file holds a line separator that is not CR or LF";
    }

    public static string FixedBuffer()
    {
        return "the field is a fixed-size buffer";
    }

    public static string DeclarationDoesNotStartItsLine()
    {
        return "the declaration does not start its line";
    }

    public static string CommentBetweenVariables()
    {
        return "a comment or a directive sits between the variables";
    }

    public static string CommentInDeclarationStart()
    {
        return "a comment or a directive sits among the attributes, the modifiers or the type, and would be repeated";
    }

    public static string AttributeDoesNotStartItsLine()
    {
        return "the attribute does not start its line";
    }

    public static string AttributeIsNotOfATypeOrMember()
    {
        return "the attribute is on an accessor, a parameter, a type parameter or a return value, not on a type or a member";
    }

    public static string CommentBesideAttribute()
    {
        return "a comment sits between the attribute and what follows it";
    }

    public static string DocIsWrittenWithStars()
    {
        return "the documentation comment is written between /** and */";
    }

    public static string DocHasCompany()
    {
        return "the documentation comment shares its lines with other code";
    }

    public static string MoreThanOneDoc()
    {
        return "more than one documentation comment sits below the attributes";
    }

    public static string DocAlreadyAbove()
    {
        return "a documentation comment already stands above the attributes";
    }

    public static string SomethingBetweenDocAndAttributes()
    {
        return "something other than white space sits between the documentation comment and the attributes";
    }
}