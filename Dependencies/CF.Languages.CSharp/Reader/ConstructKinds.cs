namespace CF.Languages.CSharp.Reader;

/// <summary>The kind names shared by the C# construct reader and catalog.</summary>
internal static class ConstructKinds
{
    /// <summary>The name of the conditional-access kind.</summary>
    public static string ConditionalAccess { get; } = "conditional-access";

    /// <summary>The name of the coalesce kind.</summary>
    public static string Coalesce { get; } = "coalesce";

    /// <summary>The name of the coalesce-assignment kind.</summary>
    public static string CoalesceAssignment { get; } = "coalesce-assignment";

    /// <summary>The name of the throw-expression kind.</summary>
    public static string ThrowExpression { get; } = "throw-expression";

    /// <summary>The name of the switch-expression kind.</summary>
    public static string SwitchExpression { get; } = "switch-expression";

    /// <summary>The name of the recursive-pattern kind.</summary>
    public static string RecursivePattern { get; } = "recursive-pattern";

    /// <summary>The name of the relational-pattern kind.</summary>
    public static string RelationalPattern { get; } = "relational-pattern";

    /// <summary>The name of the not-pattern kind.</summary>
    public static string NotPattern { get; } = "not-pattern";

    /// <summary>The name of the and-pattern kind.</summary>
    public static string AndPattern { get; } = "and-pattern";

    /// <summary>The name of the or-pattern kind.</summary>
    public static string OrPattern { get; } = "or-pattern";

    /// <summary>The name of the list-pattern kind.</summary>
    public static string ListPattern { get; } = "list-pattern";

    /// <summary>The name of the constant-pattern kind.</summary>
    public static string ConstantPattern { get; } = "constant-pattern";

    /// <summary>The name of the index-from-end kind.</summary>
    public static string IndexFromEnd { get; } = "index-from-end";

    /// <summary>The name of the range kind.</summary>
    public static string Range { get; } = "range";

    /// <summary>The name of the lambda kind.</summary>
    public static string Lambda { get; } = "lambda";

    /// <summary>The name of the anonymous-method kind.</summary>
    public static string AnonymousMethod { get; } = "anonymous-method";

    /// <summary>The name of the local-function kind.</summary>
    public static string LocalFunction { get; } = "local-function";

    /// <summary>The name of the query-expression kind.</summary>
    public static string QueryExpression { get; } = "query-expression";

    /// <summary>The name of the target-typed-new kind.</summary>
    public static string TargetTypedNew { get; } = "target-typed-new";

    /// <summary>The name of the collection-expression kind.</summary>
    public static string CollectionExpression { get; } = "collection-expression";

    /// <summary>The name of the primary-constructor kind.</summary>
    public static string PrimaryConstructor { get; } = "primary-constructor";

    /// <summary>The name of the using-declaration kind.</summary>
    public static string UsingDeclaration { get; } = "using-declaration";

    /// <summary>The name of the tuple-type kind.</summary>
    public static string TupleType { get; } = "tuple-type";

    /// <summary>The name of the tuple-literal kind.</summary>
    public static string TupleLiteral { get; } = "tuple-literal";

    /// <summary>The name of the deconstruction kind.</summary>
    public static string Deconstruction { get; } = "deconstruction";

    /// <summary>The name of the multiple-variables kind.</summary>
    public static string MultipleVariables { get; } = "multiple-variables";

    /// <summary>The name of the this-access kind.</summary>
    public static string ThisAccess { get; } = "this-access";

    /// <summary>The name of the null-comparison kind.</summary>
    public static string NullComparison { get; } = "null-comparison";

    /// <summary>The name of the null-forgiving kind.</summary>
    public static string NullForgiving { get; } = "null-forgiving";

    /// <summary>The name of the nullable-directive kind.</summary>
    public static string NullableDirective { get; } = "nullable-directive";

    /// <summary>The name of the inline-attribute kind.</summary>
    public static string InlineAttribute { get; } = "inline-attribute";

    /// <summary>The name of the doc-below-attribute kind.</summary>
    public static string DocBelowAttribute { get; } = "doc-below-attribute";
}