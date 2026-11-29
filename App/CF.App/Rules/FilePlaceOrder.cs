using CF.Core.Code;

namespace CF.App.Rules;

/// <summary>
/// The order the places of a rule are listed in: the place that sets the rule everywhere else comes last, the others by the line of
/// the file that sets them.
/// </summary>
internal sealed class FilePlaceOrder
{
    private readonly FileRulePlace _main;

    public FilePlaceOrder(FileRulePlace main)
    {
        _main = main;
    }

    /// <summary>
    /// Compares two places of the rule.
    /// </summary>
    public int Compare(FileRulePlace first, FileRulePlace second)
    {
        var firstIsMain = first == _main;
        var secondIsMain = second == _main;

        if(firstIsMain != secondIsMain)
        {
            if(firstIsMain)
                return 1;

            return -1;
        }

        return first.Line.CompareTo(second.Line);
    }
}