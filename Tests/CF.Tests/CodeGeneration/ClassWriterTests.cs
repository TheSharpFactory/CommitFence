using System.Collections.Generic;
using CF.CodeGeneration;
using Xunit;

namespace CF.Tests.CodeGeneration;

/// <summary>
/// Pins the text the generator writes for the opening of a class: modifiers, generic parameters, base class, interfaces,
/// constraints and attributes.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class ClassWriterTests
{
    /// <summary>
    /// A class is public unless another access modifier is set, and opens a block.
    /// </summary>
    [Fact]
    public void AClassWritesItsAccessModifierAndOpensABlock()
    {
        var declaration = new ClassDeclaration { Name = "Ledger", AccessModifier = AccessModifiers.Internal };

        CSharpFile.Start(4);
        CSharpFile.OpenClass(declaration);

        Assert.Equal(ExpectedText.Lines("internal class Ledger", "{"), CSharpFile.ToString());
    }

    /// <summary>
    /// A static class writes static after the access modifier.
    /// </summary>
    [Fact]
    public void AStaticClassWritesStaticAfterTheAccessModifier()
    {
        var declaration = new ClassDeclaration { Name = "Helpers", IsStatic = true };

        CSharpFile.Start(4);
        CSharpFile.OpenClass(declaration);

        Assert.Equal(ExpectedText.Lines("public static class Helpers", "{"), CSharpFile.ToString());
    }

    /// <summary>
    /// Each inheritance modifier is written after the access modifier, whether or not C# allows it on a class, one class each.
    /// </summary>
    [Fact]
    public void EveryInheritanceModifierIsWrittenAfterTheAccessModifier()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenClass(new ClassDeclaration { Name = "AbstractShape", InheritanceModifier = InheritanceModifiers.Abstract });
        CSharpFile.OpenClass(new ClassDeclaration { Name = "SealedPart", InheritanceModifier = InheritanceModifiers.Sealed });
        CSharpFile.OpenClass(new ClassDeclaration { Name = "VirtualBase", InheritanceModifier = InheritanceModifiers.Virtual });
        CSharpFile.OpenClass(new ClassDeclaration { Name = "OverrideKind", InheritanceModifier = InheritanceModifiers.Override });
        CSharpFile.OpenClass(new ClassDeclaration { Name = "NewKind", InheritanceModifier = InheritanceModifiers.New });

        var expected = ExpectedText.Lines(
            "public abstract class AbstractShape",
            "{",
            "    public sealed class SealedPart",
            "    {",
            "        public virtual class VirtualBase",
            "        {",
            "            public override class OverrideKind",
            "            {",
            "                public new class NewKind",
            "                {");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A partial class writes partial after the modifiers.
    /// </summary>
    [Fact]
    public void APartialClassWritesPartialAfterTheModifiers()
    {
        var declaration = new ClassDeclaration
        {
            Name = "Screen",
            AccessModifier = AccessModifiers.Protected,
            IsStatic = true,
            InheritanceModifier = InheritanceModifiers.Sealed,
            IsPartial = true
        };

        CSharpFile.Start(4);
        CSharpFile.OpenClass(declaration);

        Assert.Equal(ExpectedText.Lines("protected static sealed partial class Screen", "{"), CSharpFile.ToString());
    }

    /// <summary>
    /// A generic class writes its type parameters after its name and then its constraints, all on the same line.
    /// </summary>
    [Fact]
    public void AGenericClassWritesItsTypeParametersAndItsConstraints()
    {
        var declaration = new ClassDeclaration
        {
            Name = "Repository",
            GenericParams = new GenericParameterList
            {
                new GenericParameter { Name = "TEntity", Constraint = "class" },
                new GenericParameter { Name = "TId" },
                new GenericParameter { Name = "TContext", Constraint = "IContext, new()" }
            }
        };

        CSharpFile.Start(4);
        CSharpFile.OpenClass(declaration);

        var expected = ExpectedText.Lines(
            "public class Repository<TEntity, TId, TContext> where TEntity : class where TContext : IContext, new()",
            "{");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A base class alone follows a colon.
    /// </summary>
    [Fact]
    public void ABaseClassAloneFollowsAColon()
    {
        var declaration = new ClassDeclaration { Name = "Truck", BaseClass = "Vehicle" };

        CSharpFile.Start(4);
        CSharpFile.OpenClass(declaration);

        Assert.Equal(ExpectedText.Lines("public class Truck : Vehicle", "{"), CSharpFile.ToString());
    }

    /// <summary>
    /// Interfaces alone follow a colon, separated by commas.
    /// </summary>
    [Fact]
    public void InterfacesAloneFollowAColonSeparatedByCommas()
    {
        var declaration = new ClassDeclaration
        {
            Name = "Cache",
            Interfaces = new List<string> { "IDisposable", "IEnumerable<Entry>", "IFlushable" }
        };

        CSharpFile.Start(4);
        CSharpFile.OpenClass(declaration);

        Assert.Equal(ExpectedText.Lines("public class Cache : IDisposable, IEnumerable<Entry>, IFlushable", "{"), CSharpFile.ToString());
    }

    /// <summary>
    /// A base class and interfaces are written base class first; a blank base class and an empty list of interfaces write
    /// nothing.
    /// </summary>
    [Fact]
    public void ABaseClassComesBeforeTheInterfaces()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenClass(new ClassDeclaration
        {
            Name = "Boat",
            BaseClass = "Vessel",
            Interfaces = new List<string> { "ISail", "IMoor" }
        });
        CSharpFile.CloseClass();
        CSharpFile.OpenClass(new ClassDeclaration
        {
            Name = "Plain",
            BaseClass = "  ",
            Interfaces = new List<string>()
        });

        var expected = ExpectedText.Lines(
            "public class Boat : Vessel, ISail, IMoor",
            "{",
            "}",
            "public class Plain",
            "{");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// The base list comes before the constraints.
    /// </summary>
    [Fact]
    public void TheBaseListComesBeforeTheConstraints()
    {
        var declaration = new ClassDeclaration
        {
            Name = "Handler",
            BaseClass = "HandlerBase<TMessage>",
            Interfaces = new List<string> { "IHandler" },
            GenericParams = new GenericParameterList { new GenericParameter { Name = "TMessage", Constraint = "struct" } }
        };

        CSharpFile.Start(4);
        CSharpFile.OpenClass(declaration);

        var expected = ExpectedText.Lines(
            "public class Handler<TMessage> : HandlerBase<TMessage>, IHandler where TMessage : struct",
            "{");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// Attributes are written on their own lines above the class.
    /// </summary>
    [Fact]
    public void AttributesAreWrittenAboveTheClass()
    {
        var declaration = new ClassDeclaration
        {
            Name = "Settings",
            Attributes = new List<string> { "Serializable", "DebuggerDisplay(\"{Name}\")" }
        };

        CSharpFile.Start(4);
        CSharpFile.OpenClass(declaration);

        var expected = ExpectedText.Lines(
            "[Serializable]",
            "[DebuggerDisplay(\"{Name}\")]",
            "public class Settings",
            "{");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A class with a namespace writes the file-scoped namespace first, then the summary and the class.
    /// </summary>
    [Fact]
    public void AClassWithANamespaceWritesTheFileScopedNamespaceFirst()
    {
        var declaration = new ClassDeclaration
        {
            Name = "Order",
            Namespace = "Shop.Sales",
            Summary = new List<string> { "A customer order." }
        };

        CSharpFile.Start(4);
        CSharpFile.OpenClassWithNamespace(declaration);
        CSharpFile.CloseClassWithNamespace();

        var expected = ExpectedText.Lines(
            "namespace Shop.Sales;",
            "",
            "/// <summary>",
            "/// <para>A customer order.</para>",
            "/// </summary>",
            "public class Order",
            "{",
            "}");

        Assert.Equal(expected, CSharpFile.ToString());
    }

    /// <summary>
    /// A class that is closed, and a namespace that has nothing to close, write one brace.
    /// </summary>
    [Fact]
    public void ClosingAClassWritesOneBraceAndTheNamespaceNothing()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenClass(new ClassDeclaration { Name = "Door" });
        CSharpFile.CloseClass();
        CSharpFile.CloseNamespace();

        Assert.Equal(ExpectedText.Lines("public class Door", "{", "}"), CSharpFile.ToString());
    }

    /// <summary>
    /// A class written inside another is indented under it.
    /// </summary>
    [Fact]
    public void ANestedClassIsIndentedUnderItsParent()
    {
        CSharpFile.Start(4);
        CSharpFile.OpenClass(new ClassDeclaration { Name = "Outer", Summary = new List<string> { "The outer one." } });
        CSharpFile.OpenClass(new ClassDeclaration
        {
            Name = "Inner",
            AccessModifier = AccessModifiers.Private,
            Summary = new List<string> { "The inner one." }
        });

        var expected = ExpectedText.Lines(
            "",
            "/// <summary>",
            "/// <para>The outer one.</para>",
            "/// </summary>",
            "public class Outer",
            "{",
            "",
            "    /// <summary>",
            "    /// <para>The inner one.</para>",
            "    /// </summary>",
            "    private class Inner",
            "    {");

        Assert.Equal(expected, CSharpFile.ToString());
    }
}