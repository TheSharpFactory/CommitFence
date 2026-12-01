using System;
using System.Collections.Generic;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the generator writes for properties: each kind, the setter modifier, the default value, the attributes and
/// the open form with its accessors.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class PropertyWriterTests
{
    /// <summary>
    /// An auto property writes get and set.
    /// </summary>
    [Fact]
    public void AnAutoPropertyWritesGetAndSet()
    {
        var prop = new PropertyDeclaration { Name = "Count", ReturnType = TypeInfo.Int, Kind = PropertyKind.Auto };

        CSharpFile.Start(4);
        CSharpFile.Property(prop);

        Assert.Equal(ExpectedText.Lines("public int Count { get; set; }"), CSharpFile.ToString());
    }

    /// <summary>
    /// An auto property with a setter modifier writes it before set.
    /// </summary>
    [Fact]
    public void AnAutoPropertyWritesTheSetterModifierBeforeSet()
    {
        var prop = new PropertyDeclaration
        {
            Name = "Title",
            ReturnType = TypeInfo.String,
            Kind = PropertyKind.Auto,
            SetterModifier = AccessModifiers.Private
        };

        CSharpFile.Start(4);
        CSharpFile.Property(prop);

        Assert.Equal(ExpectedText.Lines("public string Title { get; private set; }"), CSharpFile.ToString());
    }

    /// <summary>
    /// An auto property without a setter writes get alone and leaves a setter modifier out.
    /// </summary>
    [Fact]
    public void AnAutoPropertyWithoutASetterWritesGetAlone()
    {
        var prop = new PropertyDeclaration
        {
            Name = "Id",
            AccessModifier = AccessModifiers.Protected,
            ReturnType = TypeInfo.Guid,
            Kind = PropertyKind.AutoNoSetter,
            SetterModifier = AccessModifiers.Internal
        };

        CSharpFile.Start(4);
        CSharpFile.Property(prop);

        Assert.Equal(ExpectedText.Lines("protected Guid Id { get; }"), CSharpFile.ToString());
    }

    /// <summary>
    /// A full property writes its getter and setter over a backing field named from the property: an underscore and the name
    /// with a small first letter. The writer stores that name in the declaration.
    /// </summary>
    [Fact]
    public void AFullPropertyNamesItsBackingFieldFromTheProperty()
    {
        var prop = new PropertyDeclaration { Name = "Amount", ReturnType = TypeInfo.Decimal, Kind = PropertyKind.Full };

        CSharpFile.Start(4);
        CSharpFile.Property(prop);

        Assert.Equal(ExpectedText.Lines("public decimal Amount { get{ return _amount; } set{ _amount = value; } }"), CSharpFile.ToString());
        Assert.Equal("_amount", prop.BackingField);
    }

    /// <summary>
    /// A full property uses the backing field that is set, and writes the setter modifier before set.
    /// </summary>
    [Fact]
    public void AFullPropertyUsesTheBackingFieldThatIsSetAndTheSetterModifier()
    {
        var prop = new PropertyDeclaration
        {
            Name = "Level",
            ReturnType = TypeInfo.Byte,
            Kind = PropertyKind.Full,
            BackingField = "_currentLevel",
            SetterModifier = AccessModifiers.Protected
        };

        CSharpFile.Start(4);
        CSharpFile.Property(prop);

        var expected = ExpectedText.Lines("public byte Level { get{ return _currentLevel; } protected set{ _currentLevel = value; } }");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A full property without a setter writes the getter alone.
    /// </summary>
    [Fact]
    public void AFullPropertyWithoutASetterWritesTheGetterAlone()
    {
        var prop = new PropertyDeclaration
        {
            Name = "X",
            ReturnType = TypeInfo.Float,
            Kind = PropertyKind.FullNoSetter,
            SetterModifier = AccessModifiers.Private
        };

        CSharpFile.Start(4);
        CSharpFile.Property(prop);

        Assert.Equal(ExpectedText.Lines("public float X { get{ return _x; } }"), CSharpFile.ToString());
        Assert.Equal("_x", prop.BackingField);
    }

    /// <summary>
    /// A default value is written after the closing brace, with a semicolon, for an auto property and for a full one.
    /// </summary>
    [Fact]
    public void ADefaultValueIsWrittenAfterTheClosingBrace()
    {
        CSharpFile.Start(4);
        CSharpFile.Property(new PropertyDeclaration
        {
            Name = "Retries",
            ReturnType = TypeInfo.Int,
            Kind = PropertyKind.Auto,
            DefaultValue = "5"
        });
        CSharpFile.Property(new PropertyDeclaration
        {
            Name = "Mode",
            ReturnType = TypeInfo.String,
            Kind = PropertyKind.AutoNoSetter,
            DefaultValue = "\"fast\""
        });
        CSharpFile.Property(new PropertyDeclaration
        {
            Name = "Limit",
            ReturnType = TypeInfo.Long,
            Kind = PropertyKind.FullNoSetter,
            DefaultValue = "9L"
        });
        CSharpFile.Property(new PropertyDeclaration
        {
            Name = "Blank",
            ReturnType = TypeInfo.Short,
            Kind = PropertyKind.Auto,
            DefaultValue = " "
        });

        var expected = ExpectedText.Lines(
            "public int Retries { get; set; } = 5;",
            "public string Mode { get; } = \"fast\";",
            "public long Limit { get{ return _limit; } } = 9L;",
            "public short Blank { get; set; }");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Attributes are written on their own lines above the property.
    /// </summary>
    [Fact]
    public void AttributesAreWrittenAboveTheProperty()
    {
        var prop = new PropertyDeclaration
        {
            Name = "Secret",
            ReturnType = TypeInfo.String,
            Attributes = new List<string> { "JsonIgnore", "Required(ErrorMessage = \"missing\")" }
        };

        CSharpFile.Start(4);
        CSharpFile.Property(prop);

        var expected = ExpectedText.Lines(
            "[JsonIgnore]",
            "[Required(ErrorMessage = \"missing\")]",
            "public string Secret { get; set; }");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A static property, a property of an interface and a property of a nullable list type.
    /// </summary>
    [Fact]
    public void StaticInterfaceAndListPropertiesWriteTheirModifiersAndTypes()
    {
        CSharpFile.Start(4);
        CSharpFile.Property(new PropertyDeclaration
        {
            Name = "Shared",
            AccessModifier = AccessModifiers.Internal,
            IsStatic = true,
            ReturnType = TypeInfo.Bool
        });
        CSharpFile.Property(new PropertyDeclaration
        {
            Name = "Size",
            IsInterfaceMember = true,
            AccessModifier = AccessModifiers.Private,
            ReturnType = TypeInfo.UShort,
            Kind = PropertyKind.AutoNoSetter
        });
        CSharpFile.Property(new PropertyDeclaration { Name = "Marks", ReturnType = TypeInfo.IntNullableList });

        var expected = ExpectedText.Lines(
            "internal static bool Shared { get; set; }",
            "ushort Size { get; }",
            "public List<int?> Marks { get; set; }");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Partial applies to methods only: a property that is marked partial is written with all its modifiers.
    /// </summary>
    [Fact]
    public void APartialPropertyIsWrittenWithAllItsModifiers()
    {
        var prop = new PropertyDeclaration
        {
            Name = "Shape",
            AccessModifier = AccessModifiers.Protected,
            IsStatic = true,
            IsPartial = true,
            ReturnType = TypeInfo.Object
        };

        CSharpFile.Start(4);
        CSharpFile.Property(prop);

        Assert.Equal(ExpectedText.Lines("protected static object Shape { get; set; }"), CSharpFile.ToString());
    }

    /// <summary>
    /// A kind of property the writer does not know is refused with its number, after the start of the property is already
    /// written: the text is left holding half a property. This is how the writer is today and is pinned as it is.
    /// </summary>
    [Fact]
    public void AnUnknownKindOfPropertyIsRefusedAfterTheSignatureIsWritten()
    {
        var prop = new PropertyDeclaration { Name = "Odd", ReturnType = TypeInfo.Int, Kind = (PropertyKind)99 };
        var refused = (ArgumentException)null;

        CSharpFile.Start(4);

        try
        {
            CSharpFile.Property(prop);
        }
        catch(ArgumentException ex)
        {
            refused = ex;
        }

        Assert.NotNull(refused);
        Assert.Equal("Property kind '99' is not supported.", refused.Message);
        Assert.Equal("public int Odd {", CSharpFile.ToString());
    }

    /// <summary>
    /// A property with a summary writes an empty line, the summary and a value tag with the type in words ("of" for the angle
    /// brackets of a generic type).
    /// </summary>
    [Fact]
    public void ASummaryIsFollowedByAValueTagWithTheTypeInWords()
    {
        var prop = new PropertyDeclaration
        {
            Name = "Regions",
            ReturnType = new TypeInfo("Region", false, false, true),
            Summary = new List<string> { "The regions of the map." }
        };

        CSharpFile.Start(4);
        CSharpFile.Property(prop);

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>The regions of the map.</para>",
            "/// </summary>",
            "/// <value>",
            "/// List of Region",
            "/// </value>",
            "public List<Region> Regions { get; set; }");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An open property writes the signature, then a block that the caller fills with its accessors and closes: the
    /// attributes of an open property are not written.
    /// </summary>
    [Fact]
    public void AnOpenPropertyWritesItsAccessorsInsideABlockAndLeavesTheAttributesOut()
    {
        var prop = new PropertyDeclaration
        {
            Name = "Ratio",
            AccessModifier = AccessModifiers.Internal,
            ReturnType = TypeInfo.Double,
            Attributes = new List<string> { "NotMapped" }
        };

        CSharpFile.Start(4);
        CSharpFile.OpenProperty(prop);
        CSharpFile.OpenGetter();
        CSharpFile.Return("_ratio");
        CSharpFile.CloseGetter();
        CSharpFile.OpenSetter();
        CSharpFile.Line("_ratio = value");
        CSharpFile.CloseSetter();
        CSharpFile.CloseProperty();

        var expected = ExpectedText.Lines(
            "internal double Ratio",
            "{",
            "    get",
            "    {",
            "        return _ratio;",
            "    }",
            "    set",
            "    {",
            "        _ratio = value;",
            "    }",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// An open property with a summary is preceded by the summary and the value tag.
    /// </summary>
    [Fact]
    public void AnOpenPropertyWithASummaryIsPrecededByItsComment()
    {
        var prop = new PropertyDeclaration
        {
            Name = "Speed",
            ReturnType = TypeInfo.Int,
            Summary = new List<string> { "Metres per second." }
        };

        CSharpFile.Start(4);
        CSharpFile.OpenProperty(prop);
        CSharpFile.CloseProperty();

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>Metres per second.</para>",
            "/// </summary>",
            "/// <value>",
            "/// int",
            "/// </value>",
            "public int Speed",
            "{",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}