using CF.Languages.CSharp.Toolchain;

namespace CF.Tests;

/// <summary>
/// One put of a text in a file, for a test that expects it to be refused.
/// </summary>
internal sealed class OneStepPut
{
    private readonly OneStepFile _file;
    private readonly string _path;
    private readonly string _text;

    public OneStepPut(OneStepFile file, string path, string text)
    {
        _file = file;
        _path = path;
        _text = text;
    }

    public void Run()
    {
        _file.Put(_path, _text);
    }
}