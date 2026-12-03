using System.Text;

namespace CF.Analysis.Fixing;

/// <summary>
/// The sentences that say why a run of a fix left a place or the whole text as it was.
/// </summary>
internal static class RunReasons
{
    private static int ShownLength { get; } = 40;

    public static string SwitchedBySymbol()
    {
        return "the file has code switched by a symbol";
    }

    public static string DoesNotParse()
    {
        return "the file does not parse";
    }

    public static string BesideDirective()
    {
        return "the place is beside a directive";
    }

    public static string NotFoundAgain()
    {
        return "the place could not be found in the code again";
    }

    public static string ChangesOverlap()
    {
        return "the changes for this place overlap each other";
    }

    public static string ChangesNothing()
    {
        return "the fix has nothing to change here";
    }

    public static string RanOutOfPasses()
    {
        return "the fix stopped after five passes before this place was done";
    }

    public static string StillBroken()
    {
        return "the place still breaks the rule after the fix";
    }

    public static string TextIsKept()
    {
        return "the expression is passed where the text of the argument is kept";
    }

    public static string TextMayBeKept()
    {
        return "the expression is passed to a call that does not resolve, which might keep the text of the argument";
    }

    public static string CodeChanged(string what)
    {
        return "the fix did not keep the code as it was: " + what;
    }

    public static string WouldBreak(string title)
    {
        return "it would break the rule \"" + title + "\"";
    }

    /// <summary>A text as it is shown in a sentence: in backticks, on one line, cut when it is long.</summary>
    public static string Quoted(string text)
    {
        var shown = new StringBuilder();

        foreach(var character in text)
        {
            if(shown.Length >= ShownLength)
            {
                shown.Append("...");
                break;
            }

            shown.Append(character == '\r' || character == '\n' ? ' ' : character);
        }

        return "`" + shown + "`";
    }
}