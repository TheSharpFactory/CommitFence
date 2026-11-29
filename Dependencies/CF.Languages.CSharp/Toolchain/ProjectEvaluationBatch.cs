using System.Collections.Generic;
using System.Threading.Tasks;
using CF.Languages.CSharp.Meaning;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Evaluates a list of projects in parallel with bounded concurrency while keeping evaluations and facts in input order.
/// </summary>
internal sealed class ProjectEvaluationBatch
{
    private readonly ProjectEvaluator _evaluator;
    private readonly IReadOnlyList<ProjectFile> _projects;
    private readonly string _treeFolder;
    private readonly ProjectEvaluation[] _evaluations;
    private readonly ProjectFact[] _facts;

    public ProjectEvaluationBatch(ProjectEvaluator evaluator, IReadOnlyList<ProjectFile> projects, string treeFolder)
    {
        _evaluator = evaluator;
        _projects = projects;
        _treeFolder = treeFolder;
        _evaluations = new ProjectEvaluation[projects.Count];
        _facts = new ProjectFact[projects.Count];
    }

    public ProjectEvaluation[] Run(int maxParallelism)
    {
        var options = new ParallelOptions { MaxDegreeOfParallelism = maxParallelism };

        Parallel.For(0, _projects.Count, options, EvaluateAt);
        return _evaluations;
    }

    public List<ProjectFact> CollectFacts()
    {
        var collected = new List<ProjectFact>();

        foreach(var fact in _facts)
        {
            if(fact != null)
                collected.Add(fact);
        }

        return collected;
    }

    private void EvaluateAt(int index)
    {
        _evaluations[index] = _evaluator.Evaluate(_projects[index], _treeFolder, out var fact);
        _facts[index] = fact;
    }
}