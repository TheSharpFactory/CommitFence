using System;
using System.Collections.Generic;
using CF.Analysis.Style;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The rules used are the ones the SDK's own naming check uses for the same two rules. What it does with three or more
/// that overlap was not compared.
/// </summary>
public sealed class NamingRuleTests
{
    private static string FiveAccesses { get; } = "public, internal, private, protected, protected_internal";

    /// <summary>
    /// One of the parts of a text between "|".
    /// </summary>
    private static string Part(string text, int index)
    {
        var at = 0;

        foreach(var range in text.AsSpan().Split('|'))
        {
            if(at == index)
                return text.AsSpan(range).ToString();

            at++;
        }

        return null;
    }

    /// <summary>
    /// A rule for a group written as "kinds|accessibilities|modifiers".
    /// </summary>
    private static NamingRule Rule(string name, string group)
    {
        return new NamingRule
        {
            Name = name,
            Group = NamingGroup.Parse(Part(group, 0), Part(group, 1), Part(group, 2)),
            Option = new StyleOption()
        };
    }

    /// <summary>
    /// The rule used for a declaration written as "kind|accessibility|modifiers", the modifiers parted by spaces.
    /// </summary>
    private static NamingRule Used(string declaration, params NamingRule[] rules)
    {
        var written = Part(declaration, 2);
        var modifiers = 0;

        foreach(var range in written.AsSpan().Split(' '))
        {
            modifiers |= NamingGroup.Modifier(written.AsSpan(range).ToString());
        }

        return NamingRule.Select(rules, NamingGroup.Kind(Part(declaration, 0)), NamingGroup.Access(Part(declaration, 1)), modifiers);
    }

    private static string UsedName(string declaration, params NamingRule[] rules)
    {
        var used = Used(declaration, rules);

        return used == null ? "none" : used.Name;
    }

    /// <summary>
    /// The narrower rule is used: by its modifiers, then its accessibilities, then its kinds. When none of them decides, the
    /// name does. The order in the file never does.
    /// </summary>
    /// <param name="x">The group of the one rule.</param>
    /// <param name="y">The group of the other.</param>
    /// <param name="declaration">A declaration in both groups.</param>
    /// <param name="expected">The rule used when x is first in the alphabet, and the one used when y is.</param>
    [Theory]
    [InlineData("interface|*|", "class, struct, interface, enum|*|", "interface|public|abstract", "xx")]
    [InlineData("method|public|", "method|public, private|", "method|public|", "xx")]
    [InlineData("method|*|", "method, property|public|", "method|public|", "yy")]
    [InlineData("method|public|", "method|*|static", "method|public|static", "yy")]
    [InlineData("field|*|static, readonly", "field|*|static", "field|public|static readonly", "xx")]
    [InlineData("field|*|const", "field|*|static", "field|public|const static", "xx")]
    [InlineData("field|public|static", "field|public, private|readonly", "field|public|static readonly", "xx")]
    [InlineData("method|public, private|", "method, property|public, protected|", "method|public|", "xx")]
    [InlineData("property, event, method|*|", "method, local_function|*|", "method|public|", "xy")]
    [InlineData("field|*|static", "field|*|readonly", "field|public|static readonly", "xy")]
    [InlineData("method|*|", "method|*|", "method|public|", "xy")]
    public void NarrowerRuleIsUsedWhateverTheOrder(string x, string y, string declaration, string expected)
    {
        var used = "";

        foreach(var isFirst in new bool[] { true, false })
        {
            var left = Rule(isFirst ? "a" : "Z", x);
            var right = Rule(isFirst ? "Z" : "a", y);
            var one = Used(declaration, left, right);
            var other = Used(declaration, right, left);

            Assert.Same(one, other);
            used += one == left ? "x" : "y";
        }

        Assert.Equal(expected, used);
    }

    /// <summary>
    /// The rules this repository has for methods: the one for all members is used for a public method, as its
    /// accessibilities are the narrower ones, and leaves the other the local functions and the private protected methods.
    /// </summary>
    [Fact]
    public void PublicMethodUsesTheRuleOfTheMembers()
    {
        var members = Rule("non_field_members", "property, event, method|" + FiveAccesses + "|");
        var methods = Rule("method", "method, local_function|*|");

        Assert.Equal("non_field_members", UsedName("method|public|", methods, members));
        Assert.Equal("method", UsedName("method|private_protected|", methods, members));
        Assert.Equal("method", UsedName("local_function|local|", methods, members));
        Assert.Equal("none", UsedName("field|public|", methods, members));
    }

    /// <summary>
    /// A constant field is static too, a constant local is not.
    /// </summary>
    [Fact]
    public void ConstantFieldIsStaticAndConstantLocalIsNot()
    {
        var constants = Rule("constants", "*|*|const");
        var statics = Rule("a_static", "*|*|static");

        Assert.Equal("a_static", UsedName("field|public|const static", statics));
        Assert.Equal("constants", UsedName("field|public|const static", statics, constants));

        Assert.Equal("none", UsedName("local|local|const", statics));
        Assert.Equal("constants", UsedName("local|local|const", statics, constants));
    }

    /// <summary>
    /// The smaller priority is used before the narrower group, and 0 is the priority of a rule that sets none.
    /// </summary>
    /// <param name="narrow">The priority of the narrower rule.</param>
    /// <param name="broad">The priority of the broader rule.</param>
    /// <param name="expected">The rule used.</param>
    [Theory]
    [InlineData(2, 1, "broad")]
    [InlineData(1, 2, "narrow")]
    [InlineData(1, 0, "broad")]
    [InlineData(0, 1, "narrow")]
    public void PriorityComesBeforeTheGroup(int narrow, int broad, string expected)
    {
        var narrowRule = new NamingRule { Name = "narrow", Priority = narrow, Group = NamingGroup.Parse("method", "public", null) };
        var broadRule = new NamingRule { Name = "broad", Priority = broad, Group = NamingGroup.Parse("method, property", "*", null) };

        Assert.Equal(expected, UsedName("method|public|", narrowRule, broadRule));
        Assert.Equal(expected, UsedName("method|public|", broadRule, narrowRule));
    }

    /// <summary>
    /// A rule that is turned off is still the one used, and so is a rule whose convention the name suits: the broader rule,
    /// which would refuse that name, is not asked.
    /// </summary>
    [Fact]
    public void RuleUsedKeepsTheBroaderOneOut()
    {
        var broad = new NamingRule
        {
            Name = "a_broad",
            Group = NamingGroup.Parse("method, property", "*", null),
            Convention = NamingConvention.Parse("y_", null, null, "pascal_case"),
            Option = new StyleOption()
        };
        var narrow = new NamingRule
        {
            Name = "narrow",
            Group = NamingGroup.Parse("method", "public", null),
            Convention = NamingConvention.Parse("x_", null, null, "pascal_case")
        };

        var used = Used("method|public|", broad, narrow);

        Assert.Same(narrow, used);
        Assert.Null(used.Option);
        Assert.True(used.Convention.Accepts("x_Method"));
        Assert.False(broad.Convention.Accepts("x_Method"));

        Assert.Same(broad, Used("method|private|", broad, narrow));
    }

    /// <summary>
    /// A missing setting or "*" allows all, an empty one or a name that is not known allows nothing, and a modifier that is
    /// not known is never met.
    /// </summary>
    /// <param name="kinds">The kinds.</param>
    /// <param name="access">The accessibilities.</param>
    /// <param name="modifiers">The modifiers.</param>
    /// <param name="matches">Whether a public static method is in the group.</param>
    [Theory]
    [InlineData(null, null, null, true)]
    [InlineData("*", "*", "", true)]
    [InlineData("gadget, method", "public", "static", true)]
    [InlineData("", "*", null, false)]
    [InlineData("gadget", "*", null, false)]
    [InlineData("METHOD", "*", null, false)]
    [InlineData("*", "", null, false)]
    [InlineData("*", "*", "static, async", false)]
    [InlineData("*", "*", "static, gadget", false)]
    public void UnknownFilterNeverAllowsMore(string kinds, string access, string modifiers, bool matches)
    {
        var group = NamingGroup.Parse(kinds, access, modifiers);

        Assert.Equal(matches, group.Matches(NamingGroup.Kind("method"), NamingGroup.Access("public"), NamingGroup.Modifier("static")));
    }

    /// <summary>
    /// Each of these three is narrower than the next one, in a circle. The answer is still the same for every order.
    /// </summary>
    [Fact]
    public void ThreeRulesInACircleGiveOneAnswer()
    {
        var first = Rule("a", "method, property, event|public, private|");
        var second = Rule("b", "method|public, private, internal|");
        var third = Rule("c", "method, property|public, protected|");

        var orders = new List<NamingRule[]>
        {
            new NamingRule[] { first, second, third },
            new NamingRule[] { first, third, second },
            new NamingRule[] { second, first, third },
            new NamingRule[] { second, third, first },
            new NamingRule[] { third, first, second },
            new NamingRule[] { third, second, first }
        };

        foreach(var order in orders)
        {
            Assert.Equal("c", UsedName("method|public|", order));
        }
    }
}