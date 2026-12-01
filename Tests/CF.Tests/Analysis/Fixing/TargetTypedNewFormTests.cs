using CF.Analysis.Fixing;
using CF.Core.Fixes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.NewWordRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The plain form of a creation written as new(), fixed through the whole run.
/// </summary>
public sealed class TargetTypedNewFormTests
{
    private static FixedCode Try(string text)
    {
        return Fix(text, ForbidKind("T-A", "target-typed-new"));
    }

    private static ImplicitObjectCreationExpressionSyntax FirstCreationOf(FixWalk walk)
    {
        foreach(var node in walk.Tree.GetRoot().DescendantNodes())
        {
            if(node is ImplicitObjectCreationExpressionSyntax creation)
                return creation;
        }

        return null;
    }

    /// <summary>
    /// A field, a local, an argument and a return are written with the type the compiler gives each creation; the initializer and
    /// the arguments stay byte for byte, and a creation inside a creation is written as well.
    /// </summary>
    [Fact]
    public void AFieldALocalAnArgumentAndAReturnAreWrittenWithTheirTypeAndTheRestIsUntouched()
    {
        var text = Lines("using System.Collections.Generic;", "", "class Person", "{", "    public string Name { get; set; }", "    public Person Friend { get; set; }", "    public Person(string name)", "    {", "    }", "}", "", "class A", "{", "    private Person _p = new(\"x\");", "", "    void Add(Person p)", "    {", "    }", "", "    Person M()", "    {", "        List<Person> list = new();", "        Add(new(\"y\"));", "        return new(\"z\") { Name = \"a\", Friend = new(\"w\") };", "    }", "}");
        var expected = Lines("using System.Collections.Generic;", "", "class Person", "{", "    public string Name { get; set; }", "    public Person Friend { get; set; }", "    public Person(string name)", "    {", "    }", "}", "", "class A", "{", "    private Person _p = new Person(\"x\");", "", "    void Add(Person p)", "    {", "    }", "", "    Person M()", "    {", "        List<Person> list = new List<Person>();", "        Add(new Person(\"y\"));", "        return new Person(\"z\") { Name = \"a\", Friend = new Person(\"w\") };", "    }", "}");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 14, 22, 23, 24, 24 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// The type is written with the shortest name that binds to it where the creation stands: the simple name beside it, the name
    /// through the namespace above, and the name of a nested type through the type that holds it.
    /// </summary>
    [Fact]
    public void TheTypeIsWrittenWithTheShortestNameThatBindsToItAtThePlace()
    {
        var text = Lines("namespace Shop.Models", "{", "    class Order", "    {", "    }", "", "    class Line", "    {", "        private Order _order = new();", "    }", "}", "", "namespace Shop.Services", "{", "    class Outer", "    {", "        public class Inner", "        {", "        }", "", "        private Inner _inner = new();", "    }", "", "    class Service", "    {", "        private Models.Order _order = new();", "        private Outer.Inner _inner = new();", "    }", "}");
        var expected = Lines("namespace Shop.Models", "{", "    class Order", "    {", "    }", "", "    class Line", "    {", "        private Order _order = new Order();", "    }", "}", "", "namespace Shop.Services", "{", "    class Outer", "    {", "        public class Inner", "        {", "        }", "", "        private Inner _inner = new Inner();", "    }", "", "    class Service", "    {", "        private Models.Order _order = new Models.Order();", "        private Outer.Inner _inner = new Outer.Inner();", "    }", "}");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 9, 21, 26, 27 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A generic type with an array argument, a nullable value type, a type parameter and a keyword type are each written as
    /// the creation really makes them.
    /// </summary>
    [Fact]
    public void AGenericTypeANullableValueTypeATypeParameterAndAKeywordTypeAreWrittenAsTheCreationMakesThem()
    {
        var text = Lines("using System.Collections.Generic;", "", "struct Point", "{", "}", "", "class A<T> where T : new()", "{", "    List<int[]> _lists = new();", "    Point? _point = new();", "    int? _count = new();", "    T _item = new();", "    Dictionary<string, List<Point>> _map = new();", "}");
        var expected = Lines("using System.Collections.Generic;", "", "struct Point", "{", "}", "", "class A<T> where T : new()", "{", "    List<int[]> _lists = new List<int[]>();", "    Point? _point = new Point();", "    int? _count = new int();", "    T _item = new T();", "    Dictionary<string, List<Point>> _map = new Dictionary<string, List<Point>>();", "}");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 9, 10, 11, 12, 13 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A type declared nowhere in the file does not resolve, so the place is left alone with the reason.
    /// </summary>
    [Fact]
    public void ATypeDeclaredNowhereInTheFileIsLeftAlone()
    {
        var text = Lines("class A", "{", "    private Missing _m = new();", "}");

        var fixedCode = Try(text);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(3, fixedCode.NotFixed[0].Line);
        Assert.Equal(26, fixedCode.NotFixed[0].Column);
        Assert.Equal("the type cannot be resolved in this file alone", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A tuple is written without new, so a creation of one is left alone with the reason, and the creation beside it is written.
    /// </summary>
    [Fact]
    public void ATupleCannotBeWrittenInANewAndIsLeftAlone()
    {
        var text = Lines("class Person", "{", "}", "", "class A", "{", "    private (int, string) _pair = new();", "    private Person _p = new();", "}");
        var expected = Lines("class Person", "{", "}", "", "class A", "{", "    private (int, string) _pair = new();", "    private Person _p = new Person();", "}");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 8 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(7, fixedCode.NotFixed[0].Line);
        Assert.Equal("the type cannot be written in code", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// The name of the type written alone would mean the type parameter of the same name, so the name that reaches the type
    /// through the global namespace is the one written.
    /// </summary>
    [Fact]
    public void ATypeHiddenByATypeParameterIsWrittenThroughTheGlobalNamespace()
    {
        var text = Lines("class Person", "{", "}", "", "class Box<Person>", "{", "    private global::Person _p = new();", "}");
        var expected = Lines("class Person", "{", "}", "", "class Box<Person>", "{", "    private global::Person _p = new global::Person();", "}");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A name that binds to another type where the creation stands is refused with the reason, before anything is written.
    /// </summary>
    [Fact]
    public void ANameThatWouldMeanAnotherTypeIsRefusedWithTheReason()
    {
        var text = Lines("class Person", "{", "}", "", "class Other", "{", "}", "", "class A", "{", "    private Person _p = new();", "}");
        var walk = FixWalker.Walk(text, SourceCodeKind.Regular, new FixInput { Text = text });
        var creation = FirstCreationOf(walk);
        var type = CreationType.MadeBy(walk.Model, creation);

        var reason = CreationType.ReasonWrittenHere(walk.Model, creation, type, "Other");

        Assert.Equal("`Other` would mean another type here", reason);
        Assert.Null(CreationType.ReasonWrittenHere(walk.Model, creation, type, "Person"));
    }

    /// <summary>
    /// A file with carriage returns and tabs keeps every other byte, a space before the parentheses included.
    /// </summary>
    [Fact]
    public void AFileWithCarriageReturnsAndTabsKeepsEveryOtherByte()
    {
        var text = WithCrLf(WithTabs(Lines("class Person", "{", "    public string Name { get; set; }", "}", "", "class A", "{", "    Person M()", "    {", "        var x = 1;", "        return new ()", "        {", "            Name = \"a\"", "        };", "    }", "}")));
        var expected = WithCrLf(WithTabs(Lines("class Person", "{", "    public string Name { get; set; }", "}", "", "class A", "{", "    Person M()", "    {", "        var x = 1;", "        return new Person ()", "        {", "            Name = \"a\"", "        };", "    }", "}")));

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
    }
}