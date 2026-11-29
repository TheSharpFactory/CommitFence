using System;
using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// The source of meaning for a tree before a push: it answers with what the test hands it, and counts how often it was asked.
/// </summary>
internal sealed class FixedMeaningSource : IMeaningSource
{
    public MeaningAnswers Before { get; set; }

    public List<MeaningRequest> Requests { get; } = new List<MeaningRequest>();

    public MeaningAnswers Collect(MeaningRequest request)
    {
        Requests.Add(request);
        return Before == null ? MeaningAnswers.Missing("csharp", "the test gave no answers for the tree before") : Before;
    }

    public IReadOnlyList<Artifact> Apply(CodeFile file, IReadOnlyList<Artifact> artifacts, MeaningAnswers answers)
    {
        throw new NotSupportedException();
    }
}