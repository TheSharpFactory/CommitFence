using System.Collections.Generic;
using CF.Analysis;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using CF.Languages.CSharp.Catalog.Types;
using CF.Languages.CSharp.Reader;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// Where C# meaning comes from: the facts our analyzer writes into the compiler's log during the review's build
///.
/// </summary>
/// <remarks>
/// It answers for the tree before a push through the toolchain, and turns the answers into the meaning properties of
/// the catalog. A review applies one set of answers to many files, so the layout of the answers is made once.
/// </remarks>
internal sealed class CSharpMeaningSource : IMeaningSource
{
    // The kinds of artifact whose rules a build alone can judge: the compiler's warnings, the project and solution files, and a
    // const field that another file may need as a constant, which one file cannot tell.
    private static readonly ArtifactTypeNeedingTheBuild[] _needingTheBuild =
    {
        new ArtifactTypeNeedingTheBuild { Name = CompilerWarningType.Name, Reason = "the rule judges the compiler's warnings, which only a build reports" },
        new ArtifactTypeNeedingTheBuild { Name = ProjectType.Name, Reason = "the rule judges project and solution files, which only a build reads" },
        new ArtifactTypeNeedingTheBuild { Name = SolutionType.Name, Reason = "the rule judges project and solution files, which only a build reads" },
        new ArtifactTypeNeedingTheBuild { Name = FieldType.Field, Reason = "the rule judges whether a const field is needed as a constant, which depends on the other files of the project and not on this code alone" }
    };

    private readonly CSharpToolchain _toolchain;
    private MeaningAnswers _laidOut;
    private MeaningApplier _applier;

    public CSharpMeaningSource(CSharpToolchain toolchain)
    {
        _toolchain = toolchain;
    }

    public MeaningAnswers Collect(MeaningRequest request)
    {
        return _toolchain.AnswerFor(request);
    }

    public IReadOnlyList<Artifact> Apply(CodeFile file, IReadOnlyList<Artifact> artifacts, MeaningAnswers answers)
    {
        if(_applier == null || !ReferenceEquals(_laidOut, answers))
        {
            _applier = new MeaningApplier(new MeaningIndex(answers));
            _laidOut = answers;
        }

        return _applier.Apply(file, artifacts);
    }

    public MeaningWithoutBuild CollectWithoutBuild(IReadOnlyList<CodeFile> files)
    {
        return new MeaningWithoutBuild { Answers = AnswersWithoutBuild(files), ArtifactTypesNeedingTheBuild = _needingTheBuild };
    }

    private static MeaningAnswers AnswersWithoutBuild(IReadOnlyList<CodeFile> files)
    {
        try
        {
            return FragmentMeaning.Of(files);
        }
        catch(SdkNotFoundException exception)
        {
            return FragmentMeaning.Missing(exception.Message);
        }
    }

    public string FindMissingCoverage(CodeFile file, MeaningAnswers answers)
    {
        if(!ProjectFileReader.IsProjectFile(file.Path))
            return null;

        var facts = ProjectFacts.For(answers);

        if(facts != null && facts.Find(file.Path) != null)
            return null;

        return $"no build evaluated {file.Path}";
    }
}