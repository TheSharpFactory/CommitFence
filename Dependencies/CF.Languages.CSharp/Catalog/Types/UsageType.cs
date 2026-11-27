using CF.Core.Code;
using static CF.Languages.CSharp.Catalog.CatalogProperties;

namespace CF.Languages.CSharp.Catalog.Types;

/// <summary>
/// The usage artifact type, known only from the build.
/// </summary>
internal static class UsageType
{
    /// <summary>The spelling of the simple name at a use.</summary>
    internal const string WrittenName = "writtenName";

    /// <summary>Makes the artifact type with its properties.</summary>
    public static ArtifactType? Create()
    {
        var properties = new List<PropertyDescriptor>
        {
            CatalogProperties.Meaning(CSharpNames.Target, PropertyValueType.Text, "What the name refers to, as the compiler resolved it: a member written as Type.Member with the type's full name and no parameters, such as System.DateTime.Now, or a type's full name. A constructor counts as its type.", NoValues),
            CatalogProperties.Meaning(CSharpNames.TargetType, PropertyValueType.Text, "The full name of the type that is used, or that holds the member that is used.", NoValues),
            CatalogProperties.Meaning(CSharpNames.TargetAssembly, PropertyValueType.Text, "The name of the assembly that type comes from.", NoValues),
            CoverageMeaning(WrittenName, PropertyValueType.Text, "The simple name as written in source, without qualification or type arguments. Empty when the use has no simple name of its own.", NoValues)
        };

        return new ArtifactType(CSharpNames.Usage, "A place where code refers to a type or to a member of a type, as the compiler resolved the name. Only known from the build.", properties, true);
    }
}