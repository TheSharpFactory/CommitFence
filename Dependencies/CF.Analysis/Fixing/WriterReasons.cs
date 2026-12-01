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
}