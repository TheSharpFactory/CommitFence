using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CF.Core.Ports;
using CF.Tests.Wire;

namespace CF.Tests.Review.Support;

/// <summary>
/// Answers MSBuild TargetFramework evaluation queries for scripted dotnet tests.
/// </summary>
internal sealed class TargetFrameworkAnswer
{
    private readonly bool _appCannotBeEvaluated;

    public TargetFrameworkAnswer(bool appCannotBeEvaluated)
    {
        _appCannotBeEvaluated = appCannotBeEvaluated;
    }

    public ProcessResult Answer(ProcessRequest request)
    {
        var name = Path.GetFileNameWithoutExtension(request.Arguments[1]);

        if(_appCannotBeEvaluated && string.CompareOrdinal(name, "App") == 0)
            return ScriptedProcessRunner.Failure(1, "error MSB4025: The project file could not be loaded.");

        var properties = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["TargetFramework"] = "net11.0",
            ["TargetFrameworks"] = string.Empty
        };
        var answer = new MsBuildWire(properties);

        return ScriptedProcessRunner.Output(JsonSerializer.Serialize(answer, WireJsonContext.Default.MsBuildWire));
    }
}