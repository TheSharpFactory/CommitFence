using System.Collections.Generic;
using System.IO;
using CF.Core.Ports;

namespace CF.Tests.Review.Support;

/// <summary>
/// Runs git, and works as a generator does while git lists the new files: its file is there when git looks and gone when
/// the listing is read.
/// </summary>
internal sealed class RegeneratingRunner : IProcessRunner
{
    private readonly IProcessRunner _inner;
    private readonly string _file;
    private readonly string _text;

    public RegeneratingRunner(IProcessRunner inner, string file, string text)
    {
        _inner = inner;
        _file = file;
        _text = text;
    }

    public int Removals { get; private set; }

    public ProcessResult Run(ProcessRequest request)
    {
        if(!new List<string>(request.Arguments).Contains("--others"))
            return _inner.Run(request);

        File.WriteAllText(_file, _text);

        var result = _inner.Run(request);

        File.Delete(_file);
        Removals++;

        return result;
    }
}