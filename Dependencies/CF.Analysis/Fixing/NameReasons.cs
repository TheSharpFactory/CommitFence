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

    public static string TypeCannotBeResolved()
    {
        return "the type cannot be resolved in this file alone";
    }

    public static string TypeWouldMeanAnother(string name)
    {
        return "`" + name + "` would mean another type here";
    }

    public static string TypeCannotBeWritten()
    {
        return "the type cannot be written in code";
    }

    public static string ComparedIsNotNullableValue()
    {
        return "the compared value is not a nullable value type";
    }

    public static string ComparedCannotBeResolved()
    {
        return "the compared value cannot be resolved in this file alone";
    }

    public static string ComparisonInExpressionTree()
    {
        return "the comparison is inside an expression tree";
    }

    public static string CommentInComparison()
    {
        return "a comment sits inside the comparison";
    }

    public static string ComparisonHasItsOwnOperator()
    {
        return "the comparison is made by an operator written for the nullable type";
    }

    public static string NotAForCounter()
    {
        return "the loop is not a for loop that declares a variable";
    }

    public static string NotAWritableName()
    {
        return "the value is not a name a variable can have";
    }

    public static string CounterNameTaken(string name)
    {
        return "`" + name + "` is already used here";
    }

    public static string CounterNamedInsideNameof()
    {
        return "the counter is named inside nameof";
    }

    public static string CounterUseDoesNotResolve()
    {
        return "a use of the counter does not resolve";
    }

    public static string CounterInExpressionTree()
    {
        return "the counter is used inside an expression tree";
    }

    public static string CounterNamesAMember()
    {
        return "the counter gives its name to a member of an anonymous type or to an element of a tuple";
    }

    public static string CounterTextIsKept()
    {
        return "the counter is passed where the text of the argument is kept";
    }
}