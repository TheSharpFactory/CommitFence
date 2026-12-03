namespace CF.Analysis.Catalog;

/// <summary>
/// The names of the artifact types and properties, written once so the catalog and the reader cannot disagree.
/// </summary>
internal static class CSharpNames
{
    public static string IfStatement { get; } = "if-statement";
    public static string Method { get; } = "method";
    public static string Class { get; } = "class";
    public static string Usage { get; } = "usage";
    public static string File { get; } = "file";

    public static string Name { get; } = "name";
    public static string WrittenAccess { get; } = "writtenAccess";
    public static string Modifiers { get; } = "modifiers";
    public static string DeclaredAccess { get; } = "declaredAccess";
    public static string ContainingType { get; } = "containingType";
    public static string ContainingTypeName { get; } = "containingTypeName";
    public static string ContainingTypeWrittenAccess { get; } = "containingTypeWrittenAccess";
    public static string ContainingTypeDeclaredAccess { get; } = "containingTypeDeclaredAccess";
    public static string ParameterCount { get; } = "parameterCount";
    public static string Statements { get; } = "statements";
    public static string Lines { get; } = "lines";
    public static string FitsOnOneLine { get; } = "fitsOnOneLine";
    public static string IsOverride { get; } = "isOverride";
    public static string DocumentationPresent { get; } = "documentationPresent";
    public static string Attributes { get; } = "attributes";
    public static string IsPartial { get; } = "isPartial";
    public static string HasBody { get; } = "hasBody";
    public static string IsExplicitInterfaceImplementation { get; } = "isExplicitInterfaceImplementation";
    public static string IsFileLocal { get; } = "isFileLocal";
    public static string NestingDepth { get; } = "nestingDepth";
    public static string IsNested { get; } = "isNested";
    public static string IsNamedLikeFile { get; } = "isNamedLikeFile";
    public static string TypesInFile { get; } = "typesInFile";
    public static string Target { get; } = "target";
    public static string TargetType { get; } = "targetType";
    public static string TargetAssembly { get; } = "targetAssembly";

    public static string StatementsInBody { get; } = "statementsInBody";
    public static string BodyFitsOnOneLine { get; } = "bodyFitsOnOneLine";
    public static string Braces { get; } = "braces";
    public static string IsElseIf { get; } = "isElseIf";
    public static string HasElse { get; } = "hasElse";

    public static string None { get; } = "none";
}