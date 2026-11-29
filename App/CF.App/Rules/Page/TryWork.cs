namespace CF.App.Rules.Page;

/// <summary>
/// One run of a plan on one code, to be done off the interface's thread: the plan and the code are what it holds, and its method is
/// what the thread runs.
/// </summary>
internal sealed class TryWork
{
    private readonly TryPlan _plan;
    private readonly string _code;

    public TryWork(TryPlan plan, string code)
    {
        _plan = plan;
        _code = code;
    }

    public TryAnswer Run()
    {
        return _plan.Run(_code);
    }
}