namespace CF.App.Review;

/// <summary>Runs the requested review on the worker thread with the scope chosen before it started.</summary>
internal sealed class ReviewRunWork
{
    private readonly ReviewExecution _execution;
    private readonly ReviewKind _kind;
    private readonly string _target;

    public ReviewRunWork(ReviewExecution execution, ReviewKind kind, string target)
    {
        _execution = execution;
        _kind = kind;
        _target = target;
    }

    public ReviewRunOutcome Run()
    {
        return _execution.Execute(_kind, _target);
    }
}