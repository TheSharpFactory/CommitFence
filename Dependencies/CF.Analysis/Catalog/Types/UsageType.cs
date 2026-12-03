using System.Collections.Generic;
using CF.Core.Code;
using static CF.Analysis.Catalog.CatalogProperties;

namespace CF.Analysis.Catalog.Types;

/// <summary>
/// The usage artifact type, known only from the build.
/// </summary>
internal static class UsageType
{
    /// <summary>The spelling of the simple name at a use.</summary>
    public static string WrittenName { get; } = "writtenName";

    /// <summary>Whether the use is a call.</summary>
    public static string IsCall { get; } = "isCall";

    /// <summary>The type arguments of what is called.</summary>
    public static string TypeArguments { get; } = "typeArguments";

    /// <summary>The parameter types that receive an argument.</summary>
    public static string PassedParameterTypes { get; } = "passedParameterTypes";

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            Meaning(CSharpNames.Target, PropertyValueType.Text, "What the name refers to, as the compiler resolved it: a member written as Type.Member with the type's full name and no parameters, such as System.DateTime.Now, or a type's full name. A constructor counts as its type.", NoValues),
            Meaning(CSharpNames.TargetType, PropertyValueType.Text, "The full name of the type that is used, or that holds the member that is used.", NoValues),
            Meaning(CSharpNames.TargetAssembly, PropertyValueType.Text, "The name of the assembly that type comes from.", NoValues),
            CoverageMeaning(WrittenName, PropertyValueType.Text, "The simple name as written in source, without qualification or type arguments. For a type written with its C# keyword (int, string), the name is the keyword. Empty when the use has no simple name of its own.", NoValues),
            CoverageMeaning(IsCall, PropertyValueType.Boolean, "Whether this place is a call: an invocation or an object creation. false for a reference to a type or a member.", NoValues),
            CoverageMeaning(TypeArguments, PropertyValueType.Text, "For a call, the type arguments of the constructed type that is created or of the generic method that is called, full names joined by a comma and a space (System.String, System.Int32). Empty when there are none and on a reference.", NoValues),
            CoverageMeaning(PassedParameterTypes, PropertyValueType.Text, "For a call, the types of the parameters that receive an argument the code wrote (or a params array), in parameter order, full names joined by a comma and a space. An argument that is the constant null does not count, and neither does a parameter left to its default value. For an extension method called as a member, the first is the type of the receiver. Empty on a reference.", NoValues)
        };

        return new ArtifactType(CSharpNames.Usage, "A place where code refers to a type or to a member of a type, as the compiler resolved the name. A type written with its C# keyword (int, string) is a use of that type.", properties, true);
    }
}