using System;
using CF.Analysis.Style;
using Xunit;

namespace CF.Tests.Analysis;

/// <summary>
/// The answers are the ones the SDK's own naming check gives for the same names and settings.
/// </summary>
public sealed class NamingConventionTests
{
    /// <summary>
    /// The names, parted by spaces, each with "+" when the convention accepts it and "-" when it does not.
    /// </summary>
    private static string Answers(NamingConvention convention, string names)
    {
        var answers = "";

        foreach(var range in names.AsSpan().Split(' '))
        {
            var name = names.AsSpan(range);

            answers += (answers.Length == 0 ? "" : " ") + name.ToString() + (convention.Accepts(name) ? "+" : "-");
        }

        return answers;
    }

    private static void AssertAnswers(NamingConvention convention, string expected)
    {
        var names = expected.Replace("+", "").Replace("-", "");

        Assert.Equal(expected, Answers(convention, names));
    }

    /// <summary>
    /// Without a separator a name is one word, and only its first letter counts for the three styles that are not about
    /// every letter. Digits and letters without case suit them all.
    /// </summary>
    /// <param name="capitalization">The style.</param>
    /// <param name="expected">The names with their answers.</param>
    [Theory]
    [InlineData("pascal_case", "Foo+ FooBar+ FOOBar+ HTTPServer+ Foo_bar+ Foo_1+ Foo1bar+ F+ foo- fooBar- foo_Bar- x_foo- _1a+ Éa+ éa- 日本+")]
    [InlineData("camel_case", "foo+ fooBAR+ foo_bar+ foo_Bar+ f+ x_foo+ Foo- FOO- Foo_1- _1a+ Éa- éa+ 日本+")]
    [InlineData("first_word_upper", "Foo+ FooBar+ Foo_Bar+ Foo_1+ foo- foo_Bar- _1a+ Éa+ éa- 日本+")]
    [InlineData("all_upper", "FOO+ FOO_BAR+ F+ Foo- FOOBar- foo_bar- Foo_1- _1a- Éa- 日本+")]
    [InlineData("all_lower", "foo+ foo_bar+ f+ Foo- fooBar- FOO_BAR- Foo_1- _1a+ Éa- éa+ 日本+")]
    public void CapitalizationIsReadFromTheLettersThatCount(string capitalization, string expected)
    {
        AssertAnswers(NamingConvention.Parse(null, null, null, capitalization), expected);
    }

    /// <summary>
    /// With a separator each word counts, and an empty one is no word.
    /// </summary>
    /// <param name="capitalization">The style.</param>
    /// <param name="expected">The names with their answers.</param>
    [Theory]
    [InlineData("pascal_case", "Foo_Bar+ FOO_BAR+ Foo_+ Foo__Bar+ Foo_1+ _1a+ Foo_bar- foo_Bar- x_foo-")]
    [InlineData("camel_case", "foo_Bar+ foo_+ fooBar+ _1a+ foo_bar- Foo_Bar- Foo_1- x_foo-")]
    [InlineData("first_word_upper", "Foo_bar+ Foo_+ Foo_1+ _1a+ Foo_Bar- Foo__Bar- foo_bar- I_Foo-")]
    [InlineData("all_upper", "FOO_BAR+ Foo_Bar- _1a-")]
    [InlineData("all_lower", "foo_bar+ _1a+ foo_Bar-")]
    public void EachWordBetweenSeparatorsCounts(string capitalization, string expected)
    {
        AssertAnswers(NamingConvention.Parse("", "", "_", capitalization), expected);
    }

    /// <summary>
    /// The prefix and the suffix are asked for as they are written, and the capitalization is about what is left.
    /// </summary>
    /// <param name="prefix">The prefix.</param>
    /// <param name="suffix">The suffix.</param>
    /// <param name="capitalization">The style.</param>
    /// <param name="expected">The names with their answers.</param>
    [Theory]
    [InlineData("I", null, "pascal_case", "IFoo+ IOStream+ I+ Ifoo- Iterator- I_Foo- iFoo- Foo-")]
    [InlineData("_", null, "camel_case", "_foo+ _fooBar+ _1a+ foo- _Foo- __foo- s_foo- 日本-")]
    [InlineData(null, "Async", "pascal_case", "FooAsync+ Async+ Fooasync- fooAsync- Foo-")]
    [InlineData("I", "Async", "pascal_case", "IFooAsync+ IAsync+ IfooAsync- IFoo- FooAsync-")]
    public void PrefixAndSuffixAreRequiredExactly(string prefix, string suffix, string capitalization, string expected)
    {
        AssertAnswers(NamingConvention.Parse(prefix, suffix, null, capitalization), expected);
    }

    /// <summary>
    /// A prefix that is common for fields is refused where it is not the one asked for, whatever the capitalization. A name
    /// without any letter is always accepted, even where a prefix is asked for.
    /// </summary>
    [Fact]
    public void FieldPrefixesAreRefusedAndNamesWithoutLettersAreNot()
    {
        AssertAnswers(NamingConvention.Parse(null, null, null, "pascal_case"), "_Foo- M_Foo- _+ __+ _1+ _12+");
        AssertAnswers(NamingConvention.Parse(null, null, null, "camel_case"), "_foo- __foo- m_foo- s_foo- t_foo- S_foo- x_foo+");
        AssertAnswers(NamingConvention.Parse("I", "Async", null, "pascal_case"), "_+ __+ _1+ _12+");
    }

    /// <summary>
    /// The description names everything the convention asks for. Without a known capitalization there is no convention.
    /// </summary>
    [Fact]
    public void ConventionIsDescribedWhenItsCapitalizationIsKnown()
    {
        Assert.Equal("Pascal case, prefix 'I', suffix 'Async', word separator '_'", NamingConvention.Parse("I", "Async", "_", "pascal_case").Description);
        Assert.Equal("camel case", NamingConvention.Parse(null, "", null, "camel_case").Description);

        Assert.Null(NamingConvention.Parse("I", null, null, null));
        Assert.Null(NamingConvention.Parse("I", null, null, "kebab"));
    }
}