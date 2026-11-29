using System;
using System.Collections.Generic;
using System.IO;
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
        var frameworkAnswer = new TargetFrameworkAnswer(appCannotBeEvaluated);

        return new ScriptedProcessRunner()
            .Route(IsVersionRequest, AnswerVersion)
            .Route(IsNugetRequest, AnswerNuget)
            .Route(IsRestoreRequest, AnswerRestore)
            .Route(new RequestWithArgument("-t:Build").Matches, AnswerBuildFailure)
            .Route(new RequestWithArgument("-getProperty:TargetFramework").Matches, frameworkAnswer.Answer)
            .Route(new RequestWithArgument("-getItem:Compile").Matches, AnswerItems);
    }

    private static bool IsVersionRequest(ProcessRequest request)
    {
        return request.Arguments.Count == 1 && string.CompareOrdinal(request.Arguments[0], "--version") == 0;
    }

    private static bool IsNugetRequest(ProcessRequest request)
    {
        return request.Arguments.Count > 0 && string.CompareOrdinal(request.Arguments[0], "nuget") == 0;
    }

    private static bool IsRestoreRequest(ProcessRequest request)
    {
        return request.Arguments.Count > 0 && string.CompareOrdinal(request.Arguments[0], "restore") == 0;
    }

    private static ProcessResult AnswerVersion(ProcessRequest request)
    {
        return ScriptedProcessRunner.Output("11.0.100\n");
    }

    private static ProcessResult AnswerNuget(ProcessRequest request)
    {
        // The restore asks where the machine keeps its packages; with no answer it restores as before.
        return ScriptedProcessRunner.Failure(1, "the packages folder is not known");
    }

    private static ProcessResult AnswerRestore(ProcessRequest request)
    {
        return ScriptedProcessRunner.Output(string.Empty);
    }

    private static ProcessResult AnswerBuildFailure(ProcessRequest request)
    {
        return ScriptedProcessRunner.Failure(1, BuildErrorOfLib);
    }

    private static ProcessResult AnswerItems(ProcessRequest request)
    {
        var name = Path.GetFileNameWithoutExtension(request.Arguments[1]);
        var isApp = string.CompareOrdinal(name, "App") == 0;
        var folder = Path.GetDirectoryName(request.Arguments[1]);
        var source = Path.Combine(folder, isApp ? "Program.cs" : "Lib.cs");
        var assembly = Path.Combine(folder, "obj", "Debug", "net11.0", name + ".dll");
        var references = isApp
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
}