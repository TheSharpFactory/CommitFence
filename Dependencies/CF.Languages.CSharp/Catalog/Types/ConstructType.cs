using System;
using System.Collections.Generic;
using System.Text;
using CF.Core.Code;
using CF.Languages.CSharp.Reader;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>The C# syntax constructs a rule can forbid.</summary>
internal static class ConstructType
{
    /// <summary>The artifact name used in a rule's for key.</summary>
    public static string Name { get; } = "construct";

    /// <summary>The property that names the kind of construct.</summary>
    public static string Kind { get; } = "kind";

    /// <summary>The property that says what the other side of a comparison with null is.</summary>
    public static string OperandKind { get; } = "operandKind";

    /// <summary>The property that says what a member accessed through this is.</summary>
    public static string MemberKind { get; } = "memberKind";

    private static readonly string[] _operandKinds = { "nullable-value", "reference", "type-parameter", "other", "none" };
    private static readonly string[] _memberKinds = { "field", "property", "method", "extension-method", "event", "other", "none" };

    /// <summary>Makes a descriptor for the construct artifact and its properties.</summary>
    public static ArtifactType Create()
    {
        return new ArtifactType(Name, "A piece of C# syntax a team may forbid, one per place it is written.",
        new PropertyDescriptor[] {
            CreateKindProperty(),
            CatalogProperties.CoverageSyntax(CSharpNames.Lines, PropertyValueType.Number, "How many lines the construct's own syntax occupies.", CatalogProperties.NoValues),
            CatalogProperties.CoverageMeaning(OperandKind, PropertyValueType.Text, "For a null-comparison, what the other side of the comparison is, as the compiler says: nullable-value (a Nullable<T>, such as int?), reference, type-parameter, or other. none on every other kind of construct. Code that no build compiled (switched off by #if) is not judged.", _operandKinds),
            CatalogProperties.CoverageMeaning(MemberKind, PropertyValueType.Text, "For a this-access, what the member reached is, as the compiler says: field, property, method, extension-method (an extension method called as if it were a member, where C# requires this.), event, or other. none on every other kind of construct. Code that no build compiled (switched off by #if) is not judged.", _memberKinds)
        })
        {
            RuleVersion = CatalogProperties.CoverageRuleVersion
        };
    }

    /// <summary>Whether the compiler fact names an operand kind a comparison with null can have.</summary>
    public static bool IsOperandKind(string value)
    {
        return value != "none" && Array.IndexOf(_operandKinds, value) >= 0;
    }

    /// <summary>Whether the compiler fact names a member kind a member access through this can have.</summary>
    public static bool IsMemberKind(string value)
    {
        return value != "none" && Array.IndexOf(_memberKinds, value) >= 0;
    }

    /// <summary>Describes each allowed kind in the catalog's description of the kind property.</summary>
    private static PropertyDescriptor CreateKindProperty()
    {
        var kinds = new KeyValuePair<string, string>[]
        {
            KeyValuePair.Create(ConstructKinds.ConditionalAccess, "Conditional member or element access (a?.b or a?[0])."),
            KeyValuePair.Create(ConstructKinds.Coalesce, "Null-coalescing (a ?? b)."),
            KeyValuePair.Create(ConstructKinds.CoalesceAssignment, "Null-coalescing assignment (a ??= b)."),
            KeyValuePair.Create(ConstructKinds.ThrowExpression, "A throw used as an expression."),
            KeyValuePair.Create(ConstructKinds.SwitchExpression, "A switch used as an expression."),
            KeyValuePair.Create(ConstructKinds.RecursivePattern, "A property or positional pattern."),
            KeyValuePair.Create(ConstructKinds.RelationalPattern, "A comparison in a pattern (> 0)."),
            KeyValuePair.Create(ConstructKinds.NotPattern, "A negated pattern (not null)."),
            KeyValuePair.Create(ConstructKinds.AndPattern, "Two patterns joined by and."),
            KeyValuePair.Create(ConstructKinds.OrPattern, "Two patterns joined by or."),
            KeyValuePair.Create(ConstructKinds.ListPattern, "A list pattern ([1, ..])."),
            KeyValuePair.Create(ConstructKinds.ConstantPattern, "A constant used directly in an is pattern (x is null)."),
            KeyValuePair.Create(ConstructKinds.IndexFromEnd, "An index counted from the end (^1)."),
            KeyValuePair.Create(ConstructKinds.Range, "A range (a..b)."),
            KeyValuePair.Create(ConstructKinds.Lambda, "A lambda, with or without parentheses around its parameters."),
            KeyValuePair.Create(ConstructKinds.AnonymousMethod, "An anonymous method written with delegate."),
            KeyValuePair.Create(ConstructKinds.LocalFunction, "A function declared inside another function or a statement block."),
            KeyValuePair.Create(ConstructKinds.QueryExpression, "A LINQ query written in query syntax (from x in items select x)."),
            KeyValuePair.Create(ConstructKinds.TargetTypedNew, "Object creation without a written type (new())."),
            KeyValuePair.Create(ConstructKinds.CollectionExpression, "A bracketed collection expression ([1, 2])."),
            KeyValuePair.Create(ConstructKinds.PrimaryConstructor, "A parameter list on a type declaration."),
            KeyValuePair.Create(ConstructKinds.UsingDeclaration, "A local variable declaration with using and no enclosing using statement."),
            KeyValuePair.Create(ConstructKinds.TupleType, "A tuple type ((int, string))."),
            KeyValuePair.Create(ConstructKinds.TupleLiteral, "A tuple expression ((1, 2))."),
            KeyValuePair.Create(ConstructKinds.Deconstruction, "A parenthesized variable designation in a deconstruction (var (a, b))."),
            KeyValuePair.Create(ConstructKinds.MultipleVariables, "A local declaration with more than one variable."),
            KeyValuePair.Create(ConstructKinds.ThisAccess, "Member access qualified with this.. An extension method called on this inside a type is written in its static form or exempted; memberKind tells it from other members."),
            KeyValuePair.Create(ConstructKinds.NullComparison, "A comparison with null written with == or != (x == null, null != x); operandKind says what the other side is."),
            KeyValuePair.Create(ConstructKinds.NullForgiving, "A postfix ! that suppresses nullable warnings."),
            KeyValuePair.Create(ConstructKinds.NullableDirective, "A #nullable directive."),
            KeyValuePair.Create(ConstructKinds.InlineAttribute, "A member or accessor attribute list whose closing bracket shares a line with the next token."),
            KeyValuePair.Create(ConstructKinds.DocBelowAttribute, "A member attribute list followed by a documentation comment before the next token.")
        };
        var values = new string[kinds.Length];
        var description = new StringBuilder("The kind of C# syntax.");

        for(var i = 0; i < kinds.Length; i++)
        {
            var kind = kinds[i];

            values[i] = kind.Key;
            description.Append(' ').Append(kind.Key).Append(" — ").Append(kind.Value);
        }

        return CatalogProperties.CoverageSyntax(Kind, PropertyValueType.Text, description.ToString(), values);
    }
}