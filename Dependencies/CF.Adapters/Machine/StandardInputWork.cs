using System;
using System.Diagnostics;
using System.IO;

namespace CF.Adapters.Machine;

/// <summary>
/// Writes the text a program is given on its standard input and closes it. What a lambda captured (the program and the
/// text) are its fields, and its method is run on a task of its own.
/// </summary>
internal sealed class StandardInputWork
{
    private readonly Process _process;
    private readonly string _standardInput;

    public StandardInputWork(Process process, string standardInput)
    {
        _process = process;
        _standardInput = standardInput;
    }

    public void Run()
    {
        try
        {
            if(!string.IsNullOrEmpty(_standardInput))
                _process.StandardInput.Write(_standardInput);

            _process.StandardInput.Close();
        }
        catch(IOException)
        {
            // the program ended without reading its input; its exit code says what happened
        }
        catch(InvalidOperationException)
        {
            // the program was stopped while its input was being written
        }
    }
}