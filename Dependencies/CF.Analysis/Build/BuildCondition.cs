using System;
using System.Globalization;

namespace CF.Analysis.Build;

/// <summary>
/// Reads one condition of a build file, as far as it can be told without building: comparisons of quoted texts and
/// properties with <c>==</c>, <c>!=</c>, <c>&lt;</c>, <c>&lt;=</c>, <c>&gt;</c> and <c>&gt;=</c>, <c>And</c>, <c>Or</c>,
/// <c>!</c>, parentheses and the version functions of MSBuild. A property that cannot be told, a function, a list of items
/// or a text the reader does not know makes its part undecided.
/// </summary>
/// <remarks>
/// MSBuild compares texts and reads its keywords without regard to case, so the reader does too.
/// </remarks>
internal sealed class BuildCondition
{
    private static string AndWord { get; } = "And";

    private static string OrWord { get; } = "Or";

    private readonly string _text;
    private readonly BuildProperties _properties;
    private int _at;
    private bool _failed;

    /// <summary>
    /// Starts the reading of a condition.
    /// </summary>
    /// <param name="text">The condition as the build file writes it.</param>
    /// <param name="properties">The properties the condition is read with.</param>
    public BuildCondition(string text, BuildProperties properties)
    {
        _text = text;
        _properties = properties;
    }

    /// <summary>
    /// The first property met that could not be told, when the answer is undecided because of one; null otherwise.
    /// </summary>
    public string UnknownProperty { get; private set; }

    /// <summary>
    /// What the condition says. An empty condition holds.
    /// </summary>
    /// <returns>True, false, or undecided when it cannot be told without building or cannot be read.</returns>
    public ConditionAnswer Answer()
    {
        if(_text.AsSpan().Trim().Length == 0)
            return ConditionAnswer.True;

        var answer = Or();

        SkipSpaces();

        if(_failed || _at < _text.Length)
            return ConditionAnswer.Undecided;

        return answer;
    }

    private ConditionAnswer Or()
    {
        var answer = And();

        while(TakeWord(OrWord))
        {
            answer = ConditionAnswers.Either(answer, And());
        }

        return answer;
    }

    private ConditionAnswer And()
    {
        var answer = Unary();

        while(TakeWord(AndWord))
        {
            answer = ConditionAnswers.Both(answer, Unary());
        }

        return answer;
    }

    private ConditionAnswer Unary()
    {
        SkipSpaces();

        if(Peek(0) == '!' && Peek(1) != '=')
        {
            _at++;

            return ConditionAnswers.Not(Unary());
        }

        return Primary();
    }

    private ConditionAnswer Primary()
    {
        SkipSpaces();

        if(Peek(0) == '(')
        {
            _at++;

            var inner = Or();

            SkipSpaces();

            if(Peek(0) != ')')
                return Fail();

            _at++;

            return inner;
        }

        var left = Operand();
        var comparison = TakeComparison();

        if(comparison == ComparisonKind.None)
            return Truth(left);

        return Compare(left, comparison, Operand());
    }

    private BuildValue Operand()
    {
        SkipSpaces();

        var first = Peek(0);

        if(first == '\'')
            return QuotedOperand();

        if((first == '$' || first == '@' || first == '%') && Peek(1) == '(')
            return GroupOperand();

        if(BuildText.IsWordCharacter(first))
            return WordOperand();

        Fail();

        return BuildValue.Unknown(null);
    }

    private BuildValue QuotedOperand()
    {
        var length = _text.AsSpan(_at + 1).IndexOf('\'');

        if(length < 0)
        {
            Fail();

            return BuildValue.Unknown(null);
        }

        var value = _properties.Expand(_text.AsSpan(_at + 1, length));

        _at += length + 2;

        return value;
    }

    private BuildValue GroupOperand()
    {
        var end = BuildText.CloseOf(_text, _at + 1);

        if(end < 0)
        {
            Fail();

            return BuildValue.Unknown(null);
        }

        var value = _properties.Expand(_text.AsSpan(_at, end - _at + 1));

        _at = end + 1;

        return value;
    }

    // a bare word, or a function such as Exists('...'), whose answer cannot be told without building
    private BuildValue WordOperand()
    {
        var start = _at;

        while(_at < _text.Length && BuildText.IsWordCharacter(_text[_at]))
        {
            _at++;
        }

        if(Peek(0) != '(')
            return BuildValue.Of(_text.AsSpan(start, _at - start).ToString());

        var end = BuildText.CloseOf(_text, _at);

        if(end < 0)
        {
            Fail();

            return BuildValue.Unknown(null);
        }

        _at = end + 1;

        return BuildValue.Unknown(null);
    }

    private ComparisonKind TakeComparison()
    {
        SkipSpaces();

        var first = Peek(0);
        var second = Peek(1);
        var kind = ComparisonKind.None;
        var length = 1;

        if(first == '=' && second == '=')
        {
            kind = ComparisonKind.Equal;
            length = 2;
        }
        else if(first == '!' && second == '=')
        {
            kind = ComparisonKind.NotEqual;
            length = 2;
        }
        else if(first == '<')
        {
            kind = second == '=' ? ComparisonKind.LessOrEqual : ComparisonKind.Less;
            length = second == '=' ? 2 : 1;
        }
        else if(first == '>')
        {
            kind = second == '=' ? ComparisonKind.GreaterOrEqual : ComparisonKind.Greater;
            length = second == '=' ? 2 : 1;
        }

        if(kind != ComparisonKind.None)
            _at += length;

        return kind;
    }

    private ConditionAnswer Compare(BuildValue left, ComparisonKind comparison, BuildValue right)
    {
        if(!left.Known || !right.Known)
            return Unknown(left.Known ? right : left);

        if(comparison == ComparisonKind.Equal || comparison == ComparisonKind.NotEqual)
        {
            var equal = AreEqual(left.Text, right.Text);

            return Of(comparison == ComparisonKind.Equal ? equal : !equal);
        }

        var order = Order(left.Text, right.Text);

        if(!order.HasValue)
            return ConditionAnswer.Undecided;

        return Of(Holds(comparison, order.Value));
    }

    private static bool Holds(ComparisonKind comparison, int order)
    {
        switch(comparison)
        {
            case ComparisonKind.Less:
                return order < 0;
            case ComparisonKind.LessOrEqual:
                return order <= 0;
            case ComparisonKind.Greater:
                return order > 0;
            case ComparisonKind.GreaterOrEqual:
                return order >= 0;
            default:
                return false;
        }
    }

    // as MSBuild compares: two numbers as numbers, two words that read true or false as true or false, any other texts without
    // regard to case
    private static bool AreEqual(string left, string right)
    {
        if(TryNumber(left, out var leftNumber) && TryNumber(right, out var rightNumber))
            return leftNumber == rightNumber;

        if(IsBoolean(left) && IsBoolean(right))
            return BuildBooleans.IsTrue(left) == BuildBooleans.IsTrue(right);

        return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsBoolean(string text)
    {
        return BuildBooleans.IsTrue(text) || BuildBooleans.IsFalse(text);
    }

    private static int? Order(string left, string right)
    {
        if(TryNumber(left, out var leftNumber) && TryNumber(right, out var rightNumber))
            return leftNumber.CompareTo(rightNumber);

        var leftVersion = BuildVersions.Read(left);
        var rightVersion = BuildVersions.Read(right);

        if(leftVersion == null || rightVersion == null)
            return null;

        return leftVersion.CompareTo(rightVersion);
    }

    private static bool TryNumber(string text, out double number)
    {
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
    }

    // an operand alone holds when it reads true, as MSBuild reads a boolean
    private ConditionAnswer Truth(BuildValue value)
    {
        if(!value.Known)
            return Unknown(value);

        if(BuildBooleans.IsTrue(value.Text))
            return ConditionAnswer.True;

        if(BuildBooleans.IsFalse(value.Text))
            return ConditionAnswer.False;

        return ConditionAnswer.Undecided;
    }

    private ConditionAnswer Unknown(BuildValue value)
    {
        if(UnknownProperty == null)
            UnknownProperty = value.UnknownProperty;

        return ConditionAnswer.Undecided;
    }

    private static ConditionAnswer Of(bool holds)
    {
        return holds ? ConditionAnswer.True : ConditionAnswer.False;
    }

    private bool TakeWord(string word)
    {
        SkipSpaces();

        var end = _at + word.Length;

        if(end > _text.Length || !_text.AsSpan(_at, word.Length).Equals(word, StringComparison.OrdinalIgnoreCase))
            return false;

        if(end < _text.Length && BuildText.IsWordCharacter(_text[end]))
            return false;

        _at = end;

        return true;
    }

    private void SkipSpaces()
    {
        while(_at < _text.Length && char.IsWhiteSpace(_text[_at]))
        {
            _at++;
        }
    }

    private char Peek(int ahead)
    {
        var place = _at + ahead;

        return place < _text.Length ? _text[place] : '\0';
    }

    private ConditionAnswer Fail()
    {
        _failed = true;

        return ConditionAnswer.Undecided;
    }
}