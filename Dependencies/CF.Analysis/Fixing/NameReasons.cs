namespace CF.Analysis.Fixing;

/// <summary>
/// The sentences the writers of names give when they leave a place as it is.
/// </summary>
internal static class NameReasons
{
    public static string ThisHasNoMemberName()
    {
        return "`this` is not followed by a member name";
    }

    public static string CommentInThisAccess()
    {
        return "a comment sits between `this`, the `.` and the name";
    }

    public static string CannotBeResolved(string name)
    {
        return "`" + name + "` cannot be resolved in this file alone";
    }

    public static string AloneWouldMean(string name, string kind)
    {
        return "`" + name + "` alone would mean the " + kind + ", not the member";
    }

    public static string AloneWouldNotMeanTheMember(string name)
    {
        return "`" + name + "` alone would not mean the member here";
    }

    public static string ExtensionNeedsThis(string name)
    {
        return "`" + name + "` is an extension method and needs `this`";
    }

    public static string NoOtherName()
    {
        return "the place does not name a type that C# writes in two ways";
    }

    public static string NameIsInsideNameof()
    {
        return "the name is inside nameof";
    }

    public static string NameIsAnAlias()
    {
        return "the name is an alias";
    }

    public static string NameDoesNotResolve()
    {
        return "the name does not resolve";
    }

    public static string NameIsInDocumentation()
    {
        return "the name is inside a documentation comment";
    }

    public static string CommentInName()
    {
        return "a comment sits inside the name";
    }

    public static string QualifiedByNoNamespace()
    {
        return "the name is qualified by something that is not a namespace";
    }

    public static string AloneDoesNotResolve(string name)
    {
        return "`" + name + "` alone does not resolve here";
    }

    public static string AloneMeansAnotherType(string name)
    {
        return "`" + name + "` alone would mean another type here";
    }

    public static string NotTheOtherName()
    {
        return "the value is not the other name of the type at the place";
    }
}