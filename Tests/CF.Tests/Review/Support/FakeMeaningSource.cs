using System.Collections.Generic;
using CF.Core.Code;
using CF.Languages.CSharp.Meaning;

namespace CF.Tests.Review.Support;

/// <summary>
/// The meaning the build would have found, as the test states it, applied to the artifacts by the product's own code.
/// </summary>
internal sealed class FakeMeaningSource : IMeaningSource
{
    private readonly MeaningAnswers _answers;

    public FakeMeaningSource(MeaningAnswers answers)
    {
        _answers = answers;
    }

    public MeaningAnswers Collect(MeaningRequest request)
    {
        return _answers;
    }

    public IReadOnlyList<Artifact> Apply(CodeFile file, IReadOnlyList<Artifact> artifacts, MeaningAnswers answers)
    {
        return new MeaningApplier(new MeaningIndex(answers)).Apply(file, artifacts);
    }
}