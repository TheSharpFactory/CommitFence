namespace CF.Tests.Review.Support;

/// <summary>
/// One valid <c>review --all</c> command-line case for <see cref="WholeTargetTests" />.
/// </summary>
internal sealed class WholeArgumentsCase
{
    public WholeArgumentsCase(string arguments, string target, string settings)
    {
        Arguments = arguments;
        Target = target;
        Settings = settings;
    }

    public string Arguments { get; }

    public string Target { get; }

    public string Settings { get; }
}