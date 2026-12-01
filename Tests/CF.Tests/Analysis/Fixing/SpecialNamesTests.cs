using System.Collections.Generic;
using CF.Analysis.Fixing;
using Xunit;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The types C# writes with a keyword, as the compiler lists them.
/// </summary>
public sealed class SpecialNamesTests
{
    /// <summary>
    /// The compiler lists seventeen types that have a keyword, each with its .NET name, and no other.
    /// </summary>
    [Fact]
    public void TheCompilerListsTheSeventeenTypesThatHaveAKeyword()
    {
        var keywords = new List<string>();
        var names = new List<string>();

        foreach(var special in SpecialNames.All)
        {
            keywords.Add(special.Keyword);
            names.Add(special.NetName);
        }

        keywords.Sort(string.CompareOrdinal);
        names.Sort(string.CompareOrdinal);

        Assert.Equal(new string[] { "bool", "byte", "char", "decimal", "double", "float", "int", "long", "nint", "nuint", "object", "sbyte", "short", "string", "uint", "ulong", "ushort" }, keywords);
        Assert.Equal(new string[] { "Boolean", "Byte", "Char", "Decimal", "Double", "Int16", "Int32", "Int64", "IntPtr", "Object", "SByte", "Single", "String", "UInt16", "UInt32", "UInt64", "UIntPtr" }, names);
    }
}