using System;
using System.Collections.Generic;
using Xunit;

namespace CF.Tests.Review.Support;

/// <summary>
/// Builds theory data and looks up named test cases for theories.
/// </summary>
internal static class NamedCases
{
    public static TheoryData<string> Names<T>(IReadOnlyList<T> cases) where T : INamedCase
    {
        var names = new TheoryData<string>();

        foreach(var testCase in cases)
        {
            names.Add(testCase.Name);
        }

        return names;
    }

    public static T Find<T>(IReadOnlyList<T> cases, string name) where T : INamedCase
    {
        foreach(var testCase in cases)
        {
            if(string.CompareOrdinal(testCase.Name, name) == 0)
                return testCase;
        }

        throw new InvalidOperationException("Unknown test case: " + name);
    }
}