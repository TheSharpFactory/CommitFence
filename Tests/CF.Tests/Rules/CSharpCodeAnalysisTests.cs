using CF.Languages.CSharp;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// Whether a C# text has code that a symbol switches on or off: a line that starts with <c>#if</c> counts only where it is a
/// directive, and not inside a string literal or a comment.
/// </summary>
public sealed class CSharpCodeAnalysisTests
{
    private static string RealSection { get; } = """"
        public class Real
        {
        #if DEBUG
            public int Level => 2;
        #else
            public int Level => 1;
        #endif
        }
        """";

    private static string InRawString { get; } = """"
        public class Quoted
        {
            public string Text => """
                #if DEBUG
                a line of text
                #endif
                """;
        }
        """";

    private static string InBlockComment { get; } = """"
        public class Commented
        {
            /*
        #if DEBUG
            public int Level => 2;
        #endif
            */
        }
        """";

    private static string OtherDirectives { get; } = """"
        #nullable enable
        #region Members
        public class Plain
        {
        }
        #endregion
        """";

    /// <summary>
    /// Only a real <c>#if</c> section is code switched by a symbol; the same line in a raw string literal or in a comment, and
    /// directives that switch nothing, are not.
    /// </summary>
    [Fact]
    public void OnlyARealConditionalDirectiveIsCodeSwitchedBySymbols()
    {
        var analysis = new CSharpCodeAnalysis();

        Assert.True(analysis.HasCodeSwitchedBySymbols(RealSection));
        Assert.False(analysis.HasCodeSwitchedBySymbols(InRawString));
        Assert.False(analysis.HasCodeSwitchedBySymbols(InBlockComment));
        Assert.False(analysis.HasCodeSwitchedBySymbols(OtherDirectives));
    }
}