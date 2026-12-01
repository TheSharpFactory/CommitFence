namespace CF.CodeGeneration;

/// <summary>
/// A type as written in a declaration: a name, optionally nullable, an array or a List. The common types are ready-made
/// in static fields.
/// </summary>
public sealed class TypeInfo
{
    /// <summary>
    /// The name of the type, without the nullable mark, the array brackets or the List.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// True when the type is written with a question mark after its name.
    /// </summary>
    public bool IsNullable { get; }

    /// <summary>
    /// True when the type is written with square brackets after its name.
    /// </summary>
    public bool IsArray { get; }

    /// <summary>
    /// True when the type is written as a List of the type.
    /// </summary>
    public bool IsList { get; }

    /// <summary>
    /// True when the name is void. Only a type made from text knows it.
    /// </summary>
    public bool IsVoid { get; }

    /// <summary>
    /// True when the name is Task. Only a type made from text knows it.
    /// </summary>
    public bool IsTask { get; }

    /// <summary>
    /// Makes a type named after a type parameter.
    /// </summary>
    /// <param name="param">The type parameter whose name is the name of the type.</param>
    /// <param name="isNullable">True to write a question mark after the name.</param>
    /// <param name="isArray">True to write square brackets after the name.</param>
    /// <param name="isList">True to write the type as a List of the type.</param>
    public TypeInfo(GenericParameter param, bool isNullable = false, bool isArray = false, bool isList = false)
    {
        Name = param.Name;
        IsNullable = isNullable;
        IsArray = isArray;
        IsList = isList;
    }

    /// <summary>
    /// Makes a type from its name.
    /// </summary>
    /// <param name="name">The name of the type as C#.</param>
    /// <param name="isNullable">True to write a question mark after the name.</param>
    /// <param name="isArray">True to write square brackets after the name.</param>
    /// <param name="isList">True to write the type as a List of the type.</param>
    public TypeInfo(string name, bool isNullable = false, bool isArray = false, bool isList = false)
    {
        Name = name;
        IsNullable = isNullable;
        IsArray = isArray;
        IsList = isList;
        IsTask = string.CompareOrdinal("Task", name) == 0;
        IsVoid = string.CompareOrdinal("void", name) == 0;
    }

    /// <summary>
    /// The type void: a method that returns nothing.
    /// </summary>
    public static readonly TypeInfo Void = new TypeInfo("void", false, false, false);

    /// <summary>
    /// The type Task: an asynchronous method that returns nothing.
    /// </summary>
    public static readonly TypeInfo Task = new TypeInfo("Task", false, false, false);

    /// <summary>
    /// The type <c>sbyte</c>.
    /// </summary>
    public static readonly TypeInfo SByte = new TypeInfo("sbyte", false, false, false);

    /// <summary>
    /// The type <c>byte</c>.
    /// </summary>
    public static readonly TypeInfo Byte = new TypeInfo("byte", false, false, false);

    /// <summary>
    /// The type <c>short</c>.
    /// </summary>
    public static readonly TypeInfo Short = new TypeInfo("short", false, false, false);

    /// <summary>
    /// The type <c>ushort</c>.
    /// </summary>
    public static readonly TypeInfo UShort = new TypeInfo("ushort", false, false, false);

    /// <summary>
    /// The type <c>int</c>.
    /// </summary>
    public static readonly TypeInfo Int = new TypeInfo("int", false, false, false);

    /// <summary>
    /// The type <c>uint</c>.
    /// </summary>
    public static readonly TypeInfo Uint = new TypeInfo("uint", false, false, false);

    /// <summary>
    /// The type <c>long</c>.
    /// </summary>
    public static readonly TypeInfo Long = new TypeInfo("long", false, false, false);

    /// <summary>
    /// The type <c>ulong</c>.
    /// </summary>
    public static readonly TypeInfo ULong = new TypeInfo("ulong", false, false, false);

    /// <summary>
    /// The type <c>float</c>.
    /// </summary>
    public static readonly TypeInfo Float = new TypeInfo("float", false, false, false);

    /// <summary>
    /// The type <c>double</c>.
    /// </summary>
    public static readonly TypeInfo Double = new TypeInfo("double", false, false, false);

    /// <summary>
    /// The type <c>decimal</c>.
    /// </summary>
    public static readonly TypeInfo Decimal = new TypeInfo("decimal", false, false, false);

    /// <summary>
    /// The type <c>string</c>.
    /// </summary>
    public static readonly TypeInfo String = new TypeInfo("string", false, false, false);

    /// <summary>
    /// The type <c>bool</c>.
    /// </summary>
    public static readonly TypeInfo Bool = new TypeInfo("bool", false, false, false);

    /// <summary>
    /// The type <c>DateTime</c>.
    /// </summary>
    public static readonly TypeInfo DateTime = new TypeInfo("DateTime", false, false, false);

    /// <summary>
    /// The type <c>DateTimeOffset</c>.
    /// </summary>
    public static readonly TypeInfo DateTimeOffset = new TypeInfo("DateTimeOffset", false, false, false);

    /// <summary>
    /// The type <c>TimeSpan</c>.
    /// </summary>
    public static readonly TypeInfo TimeSpan = new TypeInfo("TimeSpan", false, false, false);

    /// <summary>
    /// The type <c>object</c>.
    /// </summary>
    public static readonly TypeInfo Object = new TypeInfo("object", false, false, false);

    /// <summary>
    /// The type <c>Guid</c>.
    /// </summary>
    public static readonly TypeInfo Guid = new TypeInfo("Guid", false, false, false);

    /// <summary>
    /// The type <c>Type</c>.
    /// </summary>
    public static readonly TypeInfo Type = new TypeInfo("Type", false, false, false);

    /// <summary>
    /// The type <c>TypeCode</c>.
    /// </summary>
    public static readonly TypeInfo TypeCode = new TypeInfo("TypeCode", false, false, false);
    //TODO: this might need to be adjusted  .NET Core https://docs.microsoft.com/en-us/ef/core/modeling/spatial
    /// <summary>
    /// The type <c>Microsoft.SqlServer.Types.SqlGeography</c>.
    /// </summary>
    public static readonly TypeInfo SqlGeography = new TypeInfo("Microsoft.SqlServer.Types.SqlGeography", false, false, false);

    /// <summary>
    /// The type <c>Microsoft.SqlServer.Types.SqlGeometry</c>.
    /// </summary>
    public static readonly TypeInfo SqlGeometry = new TypeInfo("Microsoft.SqlServer.Types.SqlGeometry", false, false, false);

    /// <summary>
    /// The array type <c>sbyte[]</c>.
    /// </summary>
    public static readonly TypeInfo SByteArray = new TypeInfo("sbyte", false, true, false);

    /// <summary>
    /// The array type <c>byte[]</c>.
    /// </summary>
    public static readonly TypeInfo ByteArray = new TypeInfo("byte", false, true, false);

    /// <summary>
    /// The array type <c>short[]</c>.
    /// </summary>
    public static readonly TypeInfo ShortArray = new TypeInfo("short", false, true, false);

    /// <summary>
    /// The array type <c>ushort[]</c>.
    /// </summary>
    public static readonly TypeInfo UShortArray = new TypeInfo("ushort", false, true, false);

    /// <summary>
    /// The array type <c>int[]</c>.
    /// </summary>
    public static readonly TypeInfo IntArray = new TypeInfo("int", false, true, false);

    /// <summary>
    /// The array type <c>uint[]</c>.
    /// </summary>
    public static readonly TypeInfo UintArray = new TypeInfo("uint", false, true, false);

    /// <summary>
    /// The array type <c>long[]</c>.
    /// </summary>
    public static readonly TypeInfo LongArray = new TypeInfo("long", false, true, false);

    /// <summary>
    /// The array type <c>ulong[]</c>.
    /// </summary>
    public static readonly TypeInfo ULongArray = new TypeInfo("ulong", false, true, false);

    /// <summary>
    /// The array type <c>float[]</c>.
    /// </summary>
    public static readonly TypeInfo FloatArray = new TypeInfo("float", false, true, false);

    /// <summary>
    /// The array type <c>double[]</c>.
    /// </summary>
    public static readonly TypeInfo DoubleArray = new TypeInfo("double", false, true, false);

    /// <summary>
    /// The array type <c>decimal[]</c>.
    /// </summary>
    public static readonly TypeInfo DecimalArray = new TypeInfo("decimal", false, true, false);

    /// <summary>
    /// The array type <c>string[]</c>.
    /// </summary>
    public static readonly TypeInfo StringArray = new TypeInfo("string", false, true, false);

    /// <summary>
    /// The array type <c>bool[]</c>.
    /// </summary>
    public static readonly TypeInfo BoolArray = new TypeInfo("bool", false, true, false);

    /// <summary>
    /// The array type <c>DateTime[]</c>.
    /// </summary>
    public static readonly TypeInfo DateTimeArray = new TypeInfo("DateTime", false, true, false);

    /// <summary>
    /// The array type <c>DateTimeOffset[]</c>.
    /// </summary>
    public static readonly TypeInfo DateTimeOffsetArray = new TypeInfo("DateTimeOffset", false, true, false);

    /// <summary>
    /// The array type <c>TimeSpan[]</c>.
    /// </summary>
    public static readonly TypeInfo TimeSpanArray = new TypeInfo("TimeSpan", false, true, false);

    /// <summary>
    /// The array type <c>object[]</c>.
    /// </summary>
    public static readonly TypeInfo ObjectArray = new TypeInfo("object", false, true, false);

    /// <summary>
    /// The array type <c>Guid[]</c>.
    /// </summary>
    public static readonly TypeInfo GuidArray = new TypeInfo("Guid", false, true, false);

    /// <summary>
    /// The array type <c>Type[]</c>.
    /// </summary>
    public static readonly TypeInfo TypeArray = new TypeInfo("Type", false, true, false);

    /// <summary>
    /// The array type <c>TypeCode[]</c>.
    /// </summary>
    public static readonly TypeInfo TypeCodeArray = new TypeInfo("TypeCode", false, true, false);
    //TODO: this might need to be adjusted  .NET Core https://docs.microsoft.com/en-us/ef/core/modeling/spatial
    /// <summary>
    /// The array type <c>Microsoft.SqlServer.Types.SqlGeography[]</c>.
    /// </summary>
    public static readonly TypeInfo SqlGeographyArray = new TypeInfo("Microsoft.SqlServer.Types.SqlGeography", false, true, false);

    /// <summary>
    /// The array type <c>Microsoft.SqlServer.Types.SqlGeometry[]</c>.
    /// </summary>
    public static readonly TypeInfo SqlGeometryArray = new TypeInfo("Microsoft.SqlServer.Types.SqlGeometry", false, true, false);

    /// <summary>
    /// The list type <c>List&lt;sbyte&gt;</c>.
    /// </summary>
    public static readonly TypeInfo SByteList = new TypeInfo("sbyte", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;byte&gt;</c>.
    /// </summary>
    public static readonly TypeInfo ByteList = new TypeInfo("byte", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;short&gt;</c>.
    /// </summary>
    public static readonly TypeInfo ShortList = new TypeInfo("short", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;ushort&gt;</c>.
    /// </summary>
    public static readonly TypeInfo UShortList = new TypeInfo("ushort", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;int&gt;</c>.
    /// </summary>
    public static readonly TypeInfo IntList = new TypeInfo("int", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;uint&gt;</c>.
    /// </summary>
    public static readonly TypeInfo UintList = new TypeInfo("uint", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;long&gt;</c>.
    /// </summary>
    public static readonly TypeInfo LongList = new TypeInfo("long", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;ulong&gt;</c>.
    /// </summary>
    public static readonly TypeInfo ULongList = new TypeInfo("ulong", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;float&gt;</c>.
    /// </summary>
    public static readonly TypeInfo FloatList = new TypeInfo("float", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;double&gt;</c>.
    /// </summary>
    public static readonly TypeInfo DoubleList = new TypeInfo("double", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;decimal&gt;</c>.
    /// </summary>
    public static readonly TypeInfo DecimalList = new TypeInfo("decimal", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;string&gt;</c>.
    /// </summary>
    public static readonly TypeInfo StringList = new TypeInfo("string", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;bool&gt;</c>.
    /// </summary>
    public static readonly TypeInfo BoolList = new TypeInfo("bool", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;DateTime&gt;</c>.
    /// </summary>
    public static readonly TypeInfo DateTimeList = new TypeInfo("DateTime", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;DateTimeOffset&gt;</c>.
    /// </summary>
    public static readonly TypeInfo DateTimeOffsetList = new TypeInfo("DateTimeOffset", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;TimeSpan&gt;</c>.
    /// </summary>
    public static readonly TypeInfo TimeSpanList = new TypeInfo("TimeSpan", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;object&gt;</c>.
    /// </summary>
    public static readonly TypeInfo ObjectList = new TypeInfo("object", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;Guid&gt;</c>.
    /// </summary>
    public static readonly TypeInfo GuidList = new TypeInfo("Guid", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;Type&gt;</c>.
    /// </summary>
    public static readonly TypeInfo TypeList = new TypeInfo("Type", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;TypeCode&gt;</c>.
    /// </summary>
    public static readonly TypeInfo TypeCodeList = new TypeInfo("TypeCode", false, false, true);
    //TODO: this might need to be adjusted  .NET Core https://docs.microsoft.com/en-us/ef/core/modeling/spatial
    /// <summary>
    /// The list type <c>List&lt;Microsoft.SqlServer.Types.SqlGeography&gt;</c>.
    /// </summary>
    public static readonly TypeInfo SqlGeographyList = new TypeInfo("Microsoft.SqlServer.Types.SqlGeography", false, false, true);

    /// <summary>
    /// The list type <c>List&lt;Microsoft.SqlServer.Types.SqlGeometry&gt;</c>.
    /// </summary>
    public static readonly TypeInfo SqlGeometryList = new TypeInfo("Microsoft.SqlServer.Types.SqlGeometry", false, false, true);

    /// <summary>
    /// The nullable type <c>sbyte?</c>.
    /// </summary>
    public static readonly TypeInfo SByteNullable = new TypeInfo("sbyte", true, false, false);

    /// <summary>
    /// The nullable type <c>byte?</c>.
    /// </summary>
    public static readonly TypeInfo ByteNullable = new TypeInfo("byte", true, false, false);

    /// <summary>
    /// The nullable type <c>short?</c>.
    /// </summary>
    public static readonly TypeInfo ShortNullable = new TypeInfo("short", true, false, false);

    /// <summary>
    /// The nullable type <c>ushort?</c>.
    /// </summary>
    public static readonly TypeInfo UShortNullable = new TypeInfo("ushort", true, false, false);

    /// <summary>
    /// The nullable type <c>int?</c>.
    /// </summary>
    public static readonly TypeInfo IntNullable = new TypeInfo("int", true, false, false);

    /// <summary>
    /// The nullable type <c>uint?</c>.
    /// </summary>
    public static readonly TypeInfo UintNullable = new TypeInfo("uint", true, false, false);

    /// <summary>
    /// The nullable type <c>long?</c>.
    /// </summary>
    public static readonly TypeInfo LongNullable = new TypeInfo("long", true, false, false);

    /// <summary>
    /// The nullable type <c>ulong?</c>.
    /// </summary>
    public static readonly TypeInfo ULongNullable = new TypeInfo("ulong", true, false, false);

    /// <summary>
    /// The nullable type <c>float?</c>.
    /// </summary>
    public static readonly TypeInfo FloatNullable = new TypeInfo("float", true, false, false);

    /// <summary>
    /// The nullable type <c>double?</c>.
    /// </summary>
    public static readonly TypeInfo DoubleNullable = new TypeInfo("double", true, false, false);

    /// <summary>
    /// The nullable type <c>decimal?</c>.
    /// </summary>
    public static readonly TypeInfo DecimalNullable = new TypeInfo("decimal", true, false, false);

    /// <summary>
    /// The nullable type <c>bool?</c>.
    /// </summary>
    public static readonly TypeInfo BoolNullable = new TypeInfo("bool", true, false, false);

    /// <summary>
    /// The nullable type <c>DateTime?</c>.
    /// </summary>
    public static readonly TypeInfo DateTimeNullable = new TypeInfo("DateTime", true, false, false);

    /// <summary>
    /// The nullable type <c>DateTimeOffset?</c>.
    /// </summary>
    public static readonly TypeInfo DateTimeOffsetNullable = new TypeInfo("DateTimeOffset", true, false, false);

    /// <summary>
    /// The nullable type <c>TimeSpan?</c>.
    /// </summary>
    public static readonly TypeInfo TimeSpanNullable = new TypeInfo("TimeSpan", true, false, false);

    /// <summary>
    /// The nullable type <c>Guid?</c>.
    /// </summary>
    public static readonly TypeInfo GuidNullable = new TypeInfo("Guid", true, false, false);

    /// <summary>
    /// An array of the nullable type <c>sbyte?[]</c>.
    /// </summary>
    public static readonly TypeInfo SByteNullableArray = new TypeInfo("sbyte", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>byte?[]</c>.
    /// </summary>
    public static readonly TypeInfo ByteNullableArray = new TypeInfo("byte", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>short?[]</c>.
    /// </summary>
    public static readonly TypeInfo ShortNullableArray = new TypeInfo("short", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>ushort?[]</c>.
    /// </summary>
    public static readonly TypeInfo UShortNullableArray = new TypeInfo("ushort", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>int?[]</c>.
    /// </summary>
    public static readonly TypeInfo IntNullableArray = new TypeInfo("int", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>uint?[]</c>.
    /// </summary>
    public static readonly TypeInfo UintNullableArray = new TypeInfo("uint", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>long?[]</c>.
    /// </summary>
    public static readonly TypeInfo LongNullableArray = new TypeInfo("long", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>ulong?[]</c>.
    /// </summary>
    public static readonly TypeInfo ULongNullableArray = new TypeInfo("ulong", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>float?[]</c>.
    /// </summary>
    public static readonly TypeInfo FloatNullableArray = new TypeInfo("float", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>double?[]</c>.
    /// </summary>
    public static readonly TypeInfo DoubleNullableArray = new TypeInfo("double", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>decimal?[]</c>.
    /// </summary>
    public static readonly TypeInfo DecimalNullableArray = new TypeInfo("decimal", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>bool?[]</c>.
    /// </summary>
    public static readonly TypeInfo BoolNullableArray = new TypeInfo("bool", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>DateTime?[]</c>.
    /// </summary>
    public static readonly TypeInfo DateTimeNullableArray = new TypeInfo("DateTime", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>DateTimeOffset?[]</c>.
    /// </summary>
    public static readonly TypeInfo DateTimeOffsetNullableArray = new TypeInfo("DateTimeOffset", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>TimeSpan?[]</c>.
    /// </summary>
    public static readonly TypeInfo TimeSpanNullableArray = new TypeInfo("TimeSpan", true, true, false);

    /// <summary>
    /// An array of the nullable type <c>Guid?[]</c>.
    /// </summary>
    public static readonly TypeInfo GuidNullableArray = new TypeInfo("Guid", true, true, false);

    /// <summary>
    /// The list type <c>List&lt;sbyte?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo SByteNullableList = new TypeInfo("sbyte", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;byte?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo ByteNullableList = new TypeInfo("byte", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;short?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo ShortNullableList = new TypeInfo("short", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;ushort?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo UShortNullableList = new TypeInfo("ushort", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;int?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo IntNullableList = new TypeInfo("int", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;uint?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo UintNullableList = new TypeInfo("uint", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;long?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo LongNullableList = new TypeInfo("long", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;ulong?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo ULongNullableList = new TypeInfo("ulong", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;float?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo FloatNullableList = new TypeInfo("float", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;double?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo DoubleNullableList = new TypeInfo("double", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;decimal?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo DecimalNullableList = new TypeInfo("decimal", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;bool?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo BoolNullableList = new TypeInfo("bool", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;DateTime?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo DateTimeNullableList = new TypeInfo("DateTime", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;DateTimeOffset?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo DateTimeOffsetNullableList = new TypeInfo("DateTimeOffset", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;TimeSpan?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo TimeSpanNullableList = new TypeInfo("TimeSpan", true, false, true);

    /// <summary>
    /// The list type <c>List&lt;Guid?&gt;</c>.
    /// </summary>
    public static readonly TypeInfo GuidNullableList = new TypeInfo("Guid", true, false, true);

    private string _typeName = null;

    /// <summary>
    /// The type as C#: the name, then the nullable mark and the array brackets, inside a List when it is one. It is
    /// made on the first call and kept.
    /// </summary>
    /// <returns>The text of the type, such as 'int?', 'string[]' or 'List&lt;int&gt;'.</returns>
    public override string ToString()
    {
        if(string.IsNullOrWhiteSpace(_typeName))
        {
            var nullable = IsNullable ? "?" : "";
            var array = IsArray ? "[]" : "";

            _typeName = $"{Name}{nullable}{array}";

            if(IsList)
                _typeName = $"List<{_typeName}>";
        }

        return _typeName;
    }
}