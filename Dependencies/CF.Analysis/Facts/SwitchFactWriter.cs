using System.Globalization;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Facts;

/// <summary>Writes the kind of a switch statement's expression type at the location of the switch keyword.</summary>
internal static class SwitchFactWriter
{
    /// <summary>Writes an S fact with the source path, line, column and governing kind; nothing when the type does not resolve.</summary>
    public static string Write(SemanticModel model, SwitchStatementSyntax statement, CancellationToken cancellation)
    {
        var kind = GoverningKind(model, statement, cancellation);

        if(kind == null)
            return null;

        var start = model.SyntaxTree.GetLineSpan(statement.SwitchKeyword.Span, cancellation).StartLinePosition;

        return FactText.Join("S", model.SyntaxTree.FilePath, (start.Line + 1).ToString(CultureInfo.InvariantCulture),
            (start.Character + 1).ToString(CultureInfo.InvariantCulture), kind);
    }

    /// <summary>
    /// The kind of the expression type switched on: enum, integer, string, char, boolean or other; nothing when the type does
    /// not resolve or was bound with an error (a name the compiler cannot find, such as a type of a package, or one it binds to
    /// another type of the same name), which is no answer and never "other".
    /// </summary>
    public static string GoverningKind(SemanticModel model, SwitchStatementSyntax statement, CancellationToken cancellation)
    {
        var type = model.GetTypeInfo(statement.Expression, cancellation).Type;

        if(ErrorBinding.IsBoundWithError(type, model, statement.Expression.SpanStart, cancellation))
            return null;

        if(type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            type = named.TypeArguments[0];

        return KindOf(type);
    }

    private static string KindOf(ITypeSymbol type)
    {
        if(type == null || type.TypeKind == TypeKind.Error)
            return null;

        if(type.TypeKind == TypeKind.Enum)
            return "enum";

        switch(type.SpecialType)
        {
            case SpecialType.System_Byte:
            case SpecialType.System_SByte:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
            case SpecialType.System_IntPtr:
            case SpecialType.System_UIntPtr:
                return "integer";
            case SpecialType.System_String:
                return "string";
            case SpecialType.System_Char:
                return "char";
            case SpecialType.System_Boolean:
                return "boolean";
            default:
                return "other";
        }
    }
}