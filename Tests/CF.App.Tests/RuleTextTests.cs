using CF.App.Rules.Page;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// Checks how the texts about a rule are said on its page.
/// </summary>
public sealed class RuleTextTests
{
    private static readonly string[] _propertyNames = new string[] { "body", "statementsInBody" };

    /// <summary>
    /// A property's name is said in words only where it stands whole, not inside a longer name.
    /// </summary>
    [Fact]
    public void ReasonSaysOnlyWholePropertyNamesInWords()
    {
        var tryIt = new TryItViewModel();

        tryIt.SentenceChanged("if statement", _propertyNames, null);

        Assert.Equal(
            "statements in body is 2 (body), not statementsInBodyExtra, my_statementsInBody or bodyé",
            tryIt.InPageWords("statementsInBody is 2 (body), not statementsInBodyExtra, my_statementsInBody or bodyé"));
    }
}