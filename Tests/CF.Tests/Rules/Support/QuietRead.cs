namespace CF.Tests.Rules.Support;

/// <summary>
/// The two sides of an observed read that do nothing, for the side a test does not watch.
/// </summary>
internal static class QuietRead
{
    public static void Before(string path)
    {
    }

    public static void After(string path, string text)
    {
    }
}