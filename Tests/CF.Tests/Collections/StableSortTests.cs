using System.Collections.Generic;
using CF.Core.Collections;
using Xunit;

namespace CF.Tests.Collections;

/// <summary>
/// The shared sort puts items in order and keeps the order of the items that compare equal.
/// </summary>
public sealed class StableSortTests
{
    private static readonly string[] _unsortedWords = new string[] { "ccc", "bb", "a", "dd", "e", "fff" };
    private static readonly string[] _wordsByLength = new string[] { "a", "e", "bb", "dd", "ccc", "fff" };
    private static readonly string[] _oneWord = new string[] { "only" };

    /// <summary>
    /// Words of the same length keep the order they came in.
    /// </summary>
    [Fact]
    public void KeepsTheOrderOfEqualItems()
    {
        var words = new List<string>(_unsortedWords);

        StableSort.Sort(words, CompareByLength);

        Assert.Equal(_wordsByLength, words);
    }

    /// <summary>
    /// A long list sorted by last digit has its digits in order, and within one digit the numbers in the order they had.
    /// </summary>
    [Fact]
    public void SortsALongListStably()
    {
        var numbers = new List<int>();

        for(var i = 0; i < 1000; i++)
        {
            numbers.Add(i);
        }

        StableSort.Sort(numbers, CompareByLastDigit);

        Assert.Equal(1000, numbers.Count);
        Assert.Equal(0, numbers[0]);
        Assert.Equal(999, numbers[numbers.Count - 1]);
        Assert.True(IsInOrderByLastDigitThenValue(numbers));
    }

    /// <summary>
    /// An empty list and a list of one item are left as they are.
    /// </summary>
    [Fact]
    public void LeavesShortListsAsTheyAre()
    {
        var empty = new List<string>();
        var single = new List<string>(_oneWord);

        StableSort.Sort(empty, CompareByLength);
        StableSort.Sort(single, CompareByLength);

        Assert.Empty(empty);
        Assert.Equal(_oneWord, single);
    }

    private static int CompareByLength(string left, string right)
    {
        return left.Length.CompareTo(right.Length);
    }

    private static int CompareByLastDigit(int left, int right)
    {
        return (left % 10).CompareTo(right % 10);
    }

    private static bool IsInOrderByLastDigitThenValue(List<int> numbers)
    {
        for(var i = 1; i < numbers.Count; i++)
        {
            var previous = numbers[i - 1];
            var current = numbers[i];

            if(previous % 10 > current % 10)
                return false;

            if((previous % 10 == current % 10) && previous > current)
                return false;
        }

        return true;
    }
}