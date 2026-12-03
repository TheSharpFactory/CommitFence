using System.Collections.Generic;
using CF.Analysis.Reader;
using CF.Core.Code;
using static CF.Analysis.Catalog.CatalogProperties;

namespace CF.Analysis.Catalog.Types;

/// <summary>
/// The method artifact type.
/// </summary>
internal static class MethodType
{
    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            Syntax(CSharpNames.Name, PropertyValueType.Text, "The name of the method.", NoValues),
            Syntax(CSharpNames.WrittenAccess, PropertyValueType.Text, "The access keyword written in the file, or none.", WrittenAccesses),
            Syntax(CSharpNames.Modifiers, PropertyValueType.Text, "Every modifier keyword written, in the order written, separated by a space.", NoValues),
            Syntax(CSharpNames.IsOverride, PropertyValueType.Boolean, "Whether the method is written with the override keyword.", NoValues),
            PartialMethodFact(CSharpNames.IsPartial, "Whether the method is written with the partial keyword."),
            PartialMethodFact(CSharpNames.HasBody, "Whether the method has a body, a block or an expression. An abstract or extern method, a method an interface only declares, and the declaring part of a partial method have none."),
            ExplicitInterfaceImplementation("Whether the method is written with the name of its interface before its own, as void IDisposable.Dispose(): an explicit interface implementation, where C# allows no access modifier."),
            Meaning(CSharpNames.DeclaredAccess, PropertyValueType.Text, "The access the method really has, as the compiler says: the language's default applied when none is written.", DeclaredAccesses),
            Syntax(CSharpNames.ContainingType, PropertyValueType.Text, "The kind of type the method is immediately declared in, or none. A record struct is a record.", ContainingTypeKinds),
            Syntax(CSharpNames.ContainingTypeName, PropertyValueType.Text, "The name of that type, or empty.", NoValues),
            Syntax(CSharpNames.ContainingTypeWrittenAccess, PropertyValueType.Text, "The access keyword written on that type, or none.", WrittenAccesses),
            Meaning(CSharpNames.ContainingTypeDeclaredAccess, PropertyValueType.Text, "The declared access of that type, as the compiler says (every part of a partial type taken together), or none.", ContainingDeclaredAccesses),
            Syntax(CSharpNames.ParameterCount, PropertyValueType.Number, "How many parameters the method has.", NoValues),
            NewProperty(CSharpNames.NestingDepth, PropertyValueType.Number, "The deepest nesting of statement bodies, ignoring lambdas and local functions. For example, a return alone has depth 0, and an if inside a while has depth 2."),
            Syntax(CSharpNames.Statements, PropertyValueType.Number, "How many statements are directly in the body; an expression body counts one, a method without a body none.", NoValues),
            Syntax(CSharpNames.Lines, PropertyValueType.Number, "How many lines the method takes, attributes included, documentation comment not.", NoValues),
            Syntax(CSharpNames.FitsOnOneLine, PropertyValueType.Boolean, "Whether the whole method sits on one line.", NoValues),
            Syntax(CSharpNames.DocumentationPresent, PropertyValueType.Boolean, "Whether a documentation comment comes right before the method.", NoValues),
            CoverageSyntax(DocumentationCompleteness.PropertyName, PropertyValueType.Boolean, "Whether the documentation comment is complete: an inheritdoc element, or a summary, a param for every parameter, a typeparam for every type parameter, and a returns when the method returns a value (not void, Task or ValueTask). False when there is no documentation comment.", NoValues),
            Syntax(CSharpNames.Attributes, PropertyValueType.Text, "The names of the attributes, as written, separated by a comma and a space.", NoValues)
        };

        return new ArtifactType(CSharpNames.Method, "A method of a class, struct, record or interface. Constructors, local functions, lambdas and accessors are not methods.", properties);
    }

    private static PropertyDescriptor PartialMethodFact(string name, string description)
    {
        return new PropertyDescriptor
        {
            Name = name,
            Kind = PropertyKind.Syntax,
            ValueType = PropertyValueType.Boolean,
            Description = description,
            AllowedValues = NoValues,
            RuleVersion = PartialMethodRuleVersion
        };
    }
}