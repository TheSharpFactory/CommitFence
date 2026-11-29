namespace CF.App.Rules.Page;

/// <summary>
/// A text of a rule that the settings file may leave out, read as empty when it is.
/// </summary>
internal static class TextOrEmpty
{
    public static string Of(string text)
    {
        if(text == null)
            return string.Empty;

        return text;
    }
}