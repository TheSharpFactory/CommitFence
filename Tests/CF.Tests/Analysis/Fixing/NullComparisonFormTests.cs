using System.Collections.Generic;
using CF.Analysis.Fixing;
using CF.Core.Fixes;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.NewWordRules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// The plain form of a comparison of a nullable value with null, fixed through the whole run.
/// </summary>
public sealed class NullComparisonFormTests
{
    // The method a test calls, declared at the end of the class so that every line above it stays where it is.
    private static string UseAtTheEnd { get; } = "    }\n\n    void Use(bool value, int other)\n    {\n    }\n}\n";

    private static FixedCode Try(string text)
    {
        return Fix(text, ForbidKind("T-A", "null-comparison"));
    }

    /// <summary>
    /// The four ways of comparing a nullable int with null are written with HasValue, and the line around each is untouched.
    /// </summary>
    [Fact]
    public void TheFourFormsOfAComparisonWithNullAreWrittenWithHasValue()
    {
        var text = InMethod("        var p = a == null;", "        var q = a != null;", "        var r = null == a;", "        var s = null != a;", "        return 1;").Replace("bool a, bool b, bool c, int x", "int? a, int? b, int? c, int x");
        var expected = InMethod("        var p = !a.HasValue;", "        var q = a.HasValue;", "        var r = !a.HasValue;", "        var s = a.HasValue;", "        return 1;").Replace("bool a, bool b, bool c, int x", "int? a, int? b, int? c, int x");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 5, 6, 7, 8 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
        Assert.Empty(fixedCode.Changes);
    }

    /// <summary>
    /// A value that is a name, a member access, a call, an element access or already in parentheses takes HasValue as it is; any
    /// other value is put in parentheses first, and the text of the value is never changed.
    /// </summary>
    [Fact]
    public void AValueThatIsNotANameACallOrAnAccessIsPutInParentheses()
    {
        var text = InOrderClass("        var p = (a ?? b) == null;", "        var q = ((int?)o) != null;", "        var r = GetValue() != null;", "        var s = order.Total == null;", "        var t = list[0] != null;", "        var u = a + b == null;", "        var v = (int?)o == null;", "        var w = null != (a ?? b);", "        var x = this.Own == null;");
        var expected = InOrderClass("        var p = !(a ?? b).HasValue;", "        var q = ((int?)o).HasValue;", "        var r = GetValue().HasValue;", "        var s = !order.Total.HasValue;", "        var t = list[0].HasValue;", "        var u = !(a + b).HasValue;", "        var v = !((int?)o).HasValue;", "        var w = (a ?? b).HasValue;", "        var x = !this.Own.HasValue;");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
    }

    private static string InOrderClass(params string[] body)
    {
        var lines = new List<string>
        {
            "class Order",
            "{",
            "    public int? Total;",
            "}",
            string.Empty,
            "class A",
            "{",
            "    int? Own;",
            string.Empty,
            "    int? GetValue()",
            "    {",
            "        return null;",
            "    }",
            string.Empty,
            "    void M(int? a, int? b, object o, Order order, int?[] list)",
            "    {"
        };

        lines.AddRange(body);
        lines.Add("    }");
        lines.Add("}");

        return Lines(lines.ToArray());
    }

    /// <summary>
    /// A ! in front of a comparison keeps the ! of the program: the outer ! and its parentheses are not touched, and the comparison
    /// inside becomes !a.HasValue, so the text reads !(!a.HasValue). The two ! are not merged, because nothing proves it is the
    /// same without reading the surrounding code.
    /// </summary>
    [Fact]
    public void ANegatedComparisonKeepsTheOuterNotAndItsParentheses()
    {
        var text = InMethod("        var p = !(a == null);", "        var q = !(a != null);", "        return 1;").Replace("bool a, bool b, bool c, int x", "int? a, int? b, int? c, int x");
        var expected = InMethod("        var p = !(!a.HasValue);", "        var q = !(a.HasValue);", "        return 1;").Replace("bool a, bool b, bool c, int x", "int? a, int? b, int? c, int x");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A closing parenthesis that one place adds and another place leaves where it was are told apart: the file is fixed whole,
    /// and the tokens of each place line up with the original.
    /// </summary>
    [Fact]
    public void AParenthesisAddedByOnePlaceAndKeptByAnotherLineUp()
    {
        var text = InMethod("        if(a == null)", "            return 0;", "", "        var u = a + b == null;", "        return 1;").Replace("bool a, bool b, bool c, int x", "int? a, int? b, int? c, int x");
        var expected = InMethod("        if(!a.HasValue)", "            return 0;", "", "        var u = !(a + b).HasValue;", "        return 1;").Replace("bool a, bool b, bool c, int x", "int? a, int? b, int? c, int x");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 5, 8 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A comparison among other operators, in a condition, a conditional, an argument and a case guard, is written with HasValue
    /// and no parentheses around the whole.
    /// </summary>
    [Fact]
    public void AComparisonAmongOtherOperatorsGetsNoParenthesesAroundTheWhole()
    {
        var text = InMethod("        if(a == null && b != null)", "            return x == 1 ? 1 : 2;", "        var s = (a == null).ToString();", "        Use(a == null, b == null ? 3 : 4);", "        switch(x)", "        {", "            case 1 when a == null:", "                return 5;", "        }", "        return 1;").Replace("bool a, bool b, bool c, int x", "int? a, int? b, int? c, int x").Replace("    }\n}\n", UseAtTheEnd);
        var expected = InMethod("        if(!a.HasValue && b.HasValue)", "            return x == 1 ? 1 : 2;", "        var s = (!a.HasValue).ToString();", "        Use(!a.HasValue, !b.HasValue ? 3 : 4);", "        switch(x)", "        {", "            case 1 when !a.HasValue:", "                return 5;", "        }", "        return 1;").Replace("bool a, bool b, bool c, int x", "int? a, int? b, int? c, int x").Replace("    }\n}\n", UseAtTheEnd);

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 5, 5, 7, 8, 8, 11 }, fixedCode.Fixed);
        Assert.Empty(fixedCode.NotFixed);
    }

    /// <summary>
    /// A ! needs parentheses around the whole only where the expression around the comparison takes an operand that binds tighter
    /// than the equality operators.
    /// </summary>
    [Fact]
    public void ANotNeedsParenthesesWhereTheExpressionAroundBindsTighterThanEquality()
    {
        var comparison = SyntaxFactory.ParseExpression("x == null");
        var memberOf = SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, comparison, SyntaxFactory.IdentifierName("ToString"));
        var sumWith = SyntaxFactory.BinaryExpression(SyntaxKind.AddExpression, comparison, SyntaxFactory.ParseExpression("1"));
        var alone = SyntaxFactory.ParenthesizedExpression(comparison);
        var conjunction = SyntaxFactory.BinaryExpression(SyntaxKind.LogicalAndExpression, comparison, SyntaxFactory.ParseExpression("y"));

        Assert.True(NullComparisonSpot.NeedsParenthesesAround(memberOf.Expression));
        Assert.True(NullComparisonSpot.NeedsParenthesesAround(sumWith.Left));
        Assert.False(NullComparisonSpot.NeedsParenthesesAround(alone.Expression));
        Assert.False(NullComparisonSpot.NeedsParenthesesAround(conjunction.Left));
    }

    /// <summary>
    /// A string, a type parameter and a value of a type the file does not declare are compared with null by code the reader
    /// reports, and all three are left alone with their reasons.
    /// </summary>
    [Fact]
    public void AReferenceATypeParameterAndAValueThatDoesNotResolveAreLeftAlone()
    {
        var text = Lines("class A<T>", "{", "    void M(string s, T t, Missing m)", "    {", "        var p = s == null;", "        var q = t != null;", "        var r = m == null;", "    }", "}");

        var fixedCode = Try(text);

        Assert.Equal(text, fixedCode.Text);
        Assert.Empty(fixedCode.Fixed);
        Assert.Equal(3, fixedCode.NotFixed.Count);
        Assert.Equal("the compared value is not a nullable value type", fixedCode.NotFixed[0].Reason);
        Assert.Equal("the compared value is not a nullable value type", fixedCode.NotFixed[1].Reason);
        Assert.Equal("the compared value cannot be resolved in this file alone", fixedCode.NotFixed[2].Reason);
    }

    /// <summary>
    /// A comparison inside a lambda that becomes an expression tree is left alone, because the provider reads the comparison and
    /// not HasValue; the same comparison inside a lambda that stays a delegate is written.
    /// </summary>
    [Fact]
    public void AComparisonInsideAnExpressionTreeIsLeftAloneAndOneInsideADelegateIsWritten()
    {
        var text = Lines("using System;", "using System.Linq.Expressions;", "", "class Order", "{", "    public decimal? Total;", "}", "", "class A", "{", "    void M()", "    {", "        Expression<Func<Order, bool>> e = o => o.Total == null;", "        Func<Order, bool> f = o => o.Total == null;", "    }", "}");
        var expected = Lines("using System;", "using System.Linq.Expressions;", "", "class Order", "{", "    public decimal? Total;", "}", "", "class A", "{", "    void M()", "    {", "        Expression<Func<Order, bool>> e = o => o.Total == null;", "        Func<Order, bool> f = o => !o.Total.HasValue;", "    }", "}");

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Equal(new int[] { 14 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(13, fixedCode.NotFixed[0].Line);
        Assert.Equal("the comparison is inside an expression tree", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A comparison with a comment inside it is left alone, so the comment stays where it is.
    /// </summary>
    [Fact]
    public void ACommentInsideTheComparisonLeavesThePlaceAlone()
    {
        var text = InMethod("        var p = a /* none */ == null;", "        return 1;").Replace("bool a, bool b, bool c, int x", "int? a, int? b, int? c, int x");

        var fixedCode = Try(text);

        Assert.Equal(text, fixedCode.Text);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal("a comment sits inside the comparison", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A struct that has an equality operator written for its nullable type is compared by that operator, so a comparison with
    /// null is left alone, and one on a struct whose operator takes the struct itself is written.
    /// </summary>
    [Fact]
    public void AnOperatorWrittenForTheNullableTypeLeavesTheComparisonAlone()
    {
        var text = Lines("struct Own", "{", "    public static bool operator ==(Own? left, Own? right)", "    {", "        return true;", "    }", "", "    public static bool operator !=(Own? left, Own? right)", "    {", "        return false;", "    }", "}", "", "struct Plain", "{", "    public static bool operator ==(Plain left, Plain right)", "    {", "        return true;", "    }", "", "    public static bool operator !=(Plain left, Plain right)", "    {", "        return false;", "    }", "}", "", "class A", "{", "    void M(Own? own, Plain? plain)", "    {", "        var p = own == null;", "        var q = plain == null;", "    }", "}");

        var fixedCode = Try(text);

        Assert.Equal(new int[] { 32 }, fixedCode.Fixed);
        Assert.Single(fixedCode.NotFixed);
        Assert.Equal(31, fixedCode.NotFixed[0].Line);
        Assert.Equal("the comparison is made by an operator written for the nullable type", fixedCode.NotFixed[0].Reason);
    }

    /// <summary>
    /// A file with carriage returns and tabs keeps every other byte, a line break between the value and the operator included.
    /// </summary>
    [Fact]
    public void AFileWithCarriageReturnsAndTabsKeepsEveryOtherByte()
    {
        var text = WithCrLf(WithTabs(InMethod("        var p = a", "            == null;", "        var q = null !=", "            a;", "        return 1;").Replace("bool a, bool b, bool c, int x", "int? a, int? b, int? c, int x")));
        var expected = WithCrLf(WithTabs(InMethod("        var p = !a.HasValue;", "        var q = a.HasValue;", "        return 1;").Replace("bool a, bool b, bool c, int x", "int? a, int? b, int? c, int x")));

        var fixedCode = Try(text);

        Assert.Equal(expected, fixedCode.Text);
        Assert.Empty(fixedCode.NotFixed);
    }
}