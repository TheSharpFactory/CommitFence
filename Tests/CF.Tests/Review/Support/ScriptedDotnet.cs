using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CF.Core.Ports;
using CF.Tests.Wire;

namespace CF.Tests.Review.Support;

/// <summary>
/// What the dotnet command answers for two projects, App (which uses Program.cs and refers to Lib) and Lib (which uses
/// Lib.cs): how they evaluate, that packages restore, and that Lib does not build. Nothing is started.
/// </summary>
internal static class ScriptedDotnet
{
    public static string BuildErrorOfLib { get; } = "Lib.cs(4,9): error CS1002: ; expected";

    public static ScriptedProcessRunner Create(bool appCannotBeEvaluated)
    {
        return new ScriptedProcessRunner()
            .Route(request => request.Arguments.Count == 1 && request.Arguments[0] == "--version", request => ScriptedProcessRunner.Output("11.0.100\n"))
            .Route(request => request.Arguments[0] == "restore", request => ScriptedProcessRunner.Output(string.Empty))
            .Route(request => request.Arguments.Contains("-t:Build"), request => ScriptedProcessRunner.Failure(1, BuildErrorOfLib))
            .Route(request => request.Arguments.Contains("-getProperty:TargetFramework"), request => AnswerFrameworks(request, appCannotBeEvaluated))
            .Route(request => request.Arguments.Contains("-getItem:Compile"), AnswerItems);
    }

    private static ProcessResult AnswerFrameworks(ProcessRequest request, bool appCannotBeEvaluated)
    {
        if(appCannotBeEvaluated && NameOf(request) == "App")
            return ScriptedProcessRunner.Failure(1, "error MSB4025: The project file could not be loaded.");

        var properties = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["TargetFramework"] = "net11.0",
            ["TargetFrameworks"] = string.Empty
        };
        var answer = new MsBuildWire(properties);

        return ScriptedProcessRunner.Output(JsonSerializer.Serialize(answer, WireJsonContext.Default.MsBuildWire));
    }

    private static ProcessResult AnswerItems(ProcessRequest request)
    {
        var name = NameOf(request);
        var folder = Path.GetDirectoryName(request.Arguments[1]);
        var source = Path.Combine(folder, name == "App" ? "Program.cs" : "Lib.cs");
        var assembly = Path.Combine(folder, "obj", "Debug", "net11.0", name + ".dll");
        var references = name == "App"
            ? new List<MsBuildItemWire> { new MsBuildItemWire(Path.GetFullPath(Path.Combine(folder, "..", "Lib", "Lib.csproj"))) }
            : new List<MsBuildItemWire>();
        var properties = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["DefineConstants"] = string.Empty,
            ["CustomAfterDirectoryBuildTargets"] = string.Empty
        };
        var items = new Dictionary<string, List<MsBuildItemWire>>(StringComparer.Ordinal)
        {
            ["Compile"] = new List<MsBuildItemWire> { new MsBuildItemWire(source) },
            ["ProjectReference"] = references,
            ["IntermediateAssembly"] = new List<MsBuildItemWire> { new MsBuildItemWire(assembly) }
        };
        var answer = new MsBuildWire(properties, items);

        return ScriptedProcessRunner.Output(JsonSerializer.Serialize(answer, WireJsonContext.Default.MsBuildWire));
    }

    private static string NameOf(ProcessRequest request)
    {
        return Path.GetFileNameWithoutExtension(request.Arguments[1]);
    }
}