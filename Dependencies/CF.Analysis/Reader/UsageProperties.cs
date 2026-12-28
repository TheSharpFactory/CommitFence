using System.Collections.Generic;
using CF.Analysis.Catalog;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Facts;
using CF.Core.Code;

namespace CF.Analysis.Reader;

/// <summary>
/// The properties of the usage artifacts of one target. What every place says alike is one object, shared by the artifacts.
/// </summary>
internal readonly struct UsageProperties
{
    private static readonly Property _call = new Property(UsageType.IsCall, PropertyKind.Meaning, PropertyValue.FromBoolean(true));
    private static readonly Property _noCall = new Property(UsageType.IsCall, PropertyKind.Meaning, PropertyValue.FromBoolean(false));
    private static readonly Property _noWrittenName = Text(UsageType.WrittenName, string.Empty);
    private static readonly Property _noTypeArguments = Text(UsageType.TypeArguments, string.Empty);
    private static readonly Property _noParameterTypes = Text(UsageType.PassedParameterTypes, string.Empty);

    private readonly Property _target;
    private readonly Property _targetType;
    private readonly Property _targetAssembly;

    public UsageProperties(UseTarget target)
    {
        _target = Text(CSharpNames.Target, target.Used);
        _targetType = Text(CSharpNames.TargetType, target.TypeName);
        _targetAssembly = Text(CSharpNames.TargetAssembly, target.Assembly);
    }

    /// <summary>The properties of the artifact at one place, in the order of the catalog.</summary>
    public IReadOnlyList<Property> Of(UsePlace place)
    {
        return new Property[]
        {
            _target,
            _targetType,
            _targetAssembly,
            TextOr(_noWrittenName, place.WrittenName),
            place.IsCall ? _call : _noCall,
            TextOr(_noTypeArguments, place.TypeArguments),
            TextOr(_noParameterTypes, place.PassedParameterTypes)
        };
    }

    private static Property TextOr(Property empty, string text)
    {
        return text.Length == 0 ? empty : Text(empty.Name, text);
    }

    private static Property Text(string name, string text)
    {
        return new Property(name, PropertyKind.Meaning, PropertyValue.FromText(text));
    }
}