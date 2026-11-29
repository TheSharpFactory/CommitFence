using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CF.Core.Ports;
using CF.Languages.CSharp.Meaning;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Asks the build's own evaluation, without compiling, which target frameworks a project has.
/// </summary>
/// <remarks>
/// For each, it asks which source files it compiles, which projects it references, where its compiler output goes, and
/// the evaluated project properties and package references.
/// </remarks>
internal sealed class ProjectEvaluator
{
    private static int ParallelEvaluations { get; } = 4;
    private static string ImplicitSymbolsTarget { get; } = "AddImplicitDefineConstants";
    private static string MissingTargetError { get; } = "MSB4057";
    private static string PackageImportsFolderProperty { get; } = "MSBuildProjectExtensionsPath";
    private static string PackagePropsSuffix { get; } = ".nuget.g.props";
    private static string PackageTargetsSuffix { get; } = ".nuget.g.targets";

    // the compiler's build task takes a semicolon, a comma or a space between two symbols
    private static readonly SearchValues<char> _symbolSeparators = SearchValues.Create(";, ");

    private readonly DotnetTool _dotnet;

    public ProjectEvaluator(DotnetTool dotnet)
    {
        _dotnet = dotnet;
    }

    public IReadOnlyList<ProjectEvaluation> EvaluateAll(IReadOnlyList<ProjectFile> projects, string treeFolder)
    {
        var batch = new ProjectEvaluationBatch(this, projects, treeFolder);
        var evaluations = batch.Run(ParallelEvaluations);
        var facts = batch.CollectFacts();

        if(facts.Count > 0)
            ProjectFacts.RecordEvaluated(treeFolder, facts);

        return evaluations;
    }

    public ProjectEvaluation Evaluate(ProjectFile project, string treeFolder, out ProjectFact fact)
    {
        fact = null;
        try
        {
            var frameworks = ReadFrameworks(project, treeFolder, out var targetFramework);
            var relativeFile = ToolchainPaths.RelativeTo(treeFolder, project.Path);
            var factBuilder = new ProjectFactBuilder(relativeFile, targetFramework);
            var units = new List<ProjectUnit>();

            foreach(var framework in frameworks)
            {
                units.Add(ReadUnit(project, framework, treeFolder, factBuilder));
            }

            fact = factBuilder.Build();
            return ProjectEvaluation.Succeeded(project, units);
        }
        catch(JsonException exception)
        {
            // Keep the reader's diagnostic for malformed JSON, including its original position.
            var inner = exception.InnerException as JsonException;

            return ProjectEvaluation.Failed(project, inner != null ? inner.Message : exception.Message);
        }
        catch(InvalidOperationException exception)
        {
            return ProjectEvaluation.Failed(project, exception.Message);
        }
    }

    private List<string> ReadFrameworks(ProjectFile project, string treeFolder, out string targetFramework)
    {
        var answer = Ask(project, treeFolder, new List<string> { "-getProperty:TargetFramework", "-getProperty:TargetFrameworks" });
        var single = ReadProperty(answer, "TargetFramework");
        var several = ReadProperty(answer, "TargetFrameworks");

        targetFramework = !string.IsNullOrWhiteSpace(single) ? single.Trim() : several.Trim();
        var names = string.IsNullOrEmpty(single) ? SplitFrameworks(several) : new List<string> { single };

        if(names.Count == 0)
            throw new InvalidOperationException("the project has no target framework");

        return names;
    }

    private static List<string> SplitFrameworks(string several)
    {
        var names = new List<string>();
        var remaining = several.AsSpan();

        while(remaining.Length > 0)
        {
            var separator = remaining.IndexOf(';');
            var raw = separator < 0 ? remaining : remaining.Slice(0, separator);

            remaining = separator < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(separator + 1);

            var trimmed = raw.Trim();

            if(!trimmed.IsEmpty)
                names.Add(trimmed.ToString());
        }

        return names;
    }

    private static List<string> ReadDefineConstants(string value)
    {
        var symbols = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var remaining = value.AsSpan();

        while(remaining.Length > 0)
        {
            var separator = remaining.IndexOfAny(_symbolSeparators);
            var raw = separator < 0 ? remaining : remaining.Slice(0, separator);

            remaining = separator < 0 ? ReadOnlySpan<char>.Empty : remaining.Slice(separator + 1);

            var trimmed = raw.Trim();

            if(trimmed.IsEmpty)
                continue;

            var symbol = trimmed.ToString();

            if(seen.Add(symbol))
                symbols.Add(symbol);
        }

        return symbols;
    }

    private ProjectUnit ReadUnit(ProjectFile project, string framework, string treeFolder, ProjectFactBuilder factBuilder)
    {
        var arguments = new List<string>
        {
            "-p:TargetFramework=" + framework,
            "-getItem:Compile",
            "-getItem:ProjectReference",
            "-getItem:IntermediateAssembly",
            "-getItem:PackageReference",
            "-getItem:PackageVersion",
            "-getProperty:DefineConstants",
            "-getProperty:CustomAfterDirectoryBuildTargets",
            "-getProperty:Nullable",
            "-getProperty:ImplicitUsings",
            "-getProperty:GenerateDocumentationFile",
            "-getProperty:EnforceCodeStyleInBuild",
            "-getProperty:RootNamespace",
            "-getProperty:SatelliteResourceLanguages",
            "-getProperty:ResourceLanguages",
            "-getProperty:OutputType",
            "-getProperty:IsTestProject",
            "-getProperty:RestorePackagesWithLockFile",
            "-getProperty:ManagePackageVersionsCentrally",
            "-getProperty:UseWPF",
            "-getProperty:UseWindowsForms",
            "-getProperty:UseMaui",
            "-getProperty:" + PackageImportsFolderProperty
        };
        var result = RunWithImplicitSymbols(project, treeFolder, arguments);
        var answer = ReadAnswer(result);

        if(answer.Items == null)
            throw new JsonException("the build's answer has no item groups");

        var items = answer.Items;
        var compile = ReadFullPathSet(items, "Compile");
        var references = ReadFullPaths(items, "ProjectReference");
        var assemblies = ReadFullPaths(items, "IntermediateAssembly");
        var assembly = assemblies.Count > 0 ? assemblies[0] : string.Empty;
        var symbols = ReadDefineConstants(ReadProperty(answer, "DefineConstants"));

        if(answer.Properties != null)
            factBuilder.AddUnitProperties(answer.Properties);

        var manageCentrally = answer.Properties != null
            && answer.Properties.TryGetValue("ManagePackageVersionsCentrally", out var central)
            && central != null
            && string.Equals(central.Trim(), "true", StringComparison.OrdinalIgnoreCase);

        ReadPackages(result.Output, manageCentrally, factBuilder);
        return new ProjectUnit
        {
            Project = project,
            Framework = framework,
            CompileFiles = compile,
            ReferencedProjects = references,
            IntermediateAssembly = assembly,
            DefineConstants = symbols,
            RepositoryAfterTargets = ReadProperty(answer, "CustomAfterDirectoryBuildTargets"),
            PackageImportFiles = ReadPackageImportFiles(answer, project)
        };
    }

    /// <summary>
    /// The two files a restore writes in the folder the build names for them, called after the project file: the build
    /// imports one before the project's own lines and one after, so what a package sets is part of an evaluation only
    /// once they are there.
    /// </summary>
    /// <returns>
    /// The full paths of the files, or none when the build names no folder.
    /// </returns>
    private static List<string> ReadPackageImportFiles(MsBuildAnswerDto answer, ProjectFile project)
    {
        var files = new List<string>();

        if(answer.Properties == null || !answer.Properties.TryGetValue(PackageImportsFolderProperty, out var folder) || string.IsNullOrWhiteSpace(folder))
            return files;

        var fileName = Path.GetFileName(project.Path);
        var trimmed = folder.Trim();

        if(!Path.IsPathRooted(trimmed))
            trimmed = Path.Combine(ToolchainPaths.FolderOf(project.Path), trimmed);

        files.Add(ToolchainPaths.Normalize(Path.Combine(trimmed, fileName + PackagePropsSuffix)));
        files.Add(ToolchainPaths.Normalize(Path.Combine(trimmed, fileName + PackageTargetsSuffix)));

        return files;
    }

    private static HashSet<string> ReadFullPathSet(Dictionary<string, List<MsBuildItemDto>> items, string name)
    {
        var set = new HashSet<string>(ToolchainPaths.Comparer);

        foreach(var path in ReadFullPaths(items, name))
        {
            set.Add(path);
        }

        return set;
    }

    private static void ReadPackages(string output, bool manageCentrally, ProjectFactBuilder factBuilder)
    {
        using(var document = JsonDocument.Parse(output))
        {
            if(!document.RootElement.TryGetProperty("Items", out var items) || items.ValueKind != JsonValueKind.Object)
                return;

            var centralPins = manageCentrally ? ReadCentralPins(items) : null;

            if(!items.TryGetProperty("PackageReference", out var references) || references.ValueKind != JsonValueKind.Array)
                return;

            foreach(var item in references.EnumerateArray())
            {
                if(item.ValueKind != JsonValueKind.Object)
                    continue;

                var identity = ReadJsonString(item, "Identity");

                if(identity == null)
                    continue;

                var version = ReadJsonString(item, "Version");
                var versionOverride = ReadJsonString(item, "VersionOverride");
                var trimmed = identity.Trim();
                var centrallyPinned = centralPins != null
                    && string.IsNullOrWhiteSpace(versionOverride)
                    && centralPins.TryGetValue(trimmed, out var pinned)
                    && pinned;

                factBuilder.AddPackage(identity, version, versionOverride, centrallyPinned);
            }
        }
    }

    private static Dictionary<string, bool> ReadCentralPins(JsonElement items)
    {
        // NuGet package IDs are case-insensitive across PackageReference and PackageVersion.
        var centralPins = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        if(!items.TryGetProperty("PackageVersion", out var versions) || versions.ValueKind != JsonValueKind.Array)
            return centralPins;

        foreach(var item in versions.EnumerateArray())
        {
            if(item.ValueKind != JsonValueKind.Object)
                continue;

            var identity = ReadJsonString(item, "Identity");

            if(identity == null)
                continue;

            var trimmed = identity.Trim();

            if(trimmed.Length == 0)
                continue;

            centralPins[trimmed] = ProjectFactBuilder.IsExactPin(ReadJsonString(item, "Version"));
        }

        return centralPins;
    }

    private static string ReadJsonString(JsonElement element, string propertyName)
    {
        if(element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String)
            return value.GetString();

        return null;
    }

    private static string ReadProperty(MsBuildAnswerDto answer, string name)
    {
        if(answer.Properties == null || !answer.Properties.TryGetValue(name, out var value))
            throw new JsonException($"the build's answer has no '{name}' property");

        return value != null ? value : string.Empty;
    }

    private static List<string> ReadFullPaths(Dictionary<string, List<MsBuildItemDto>> items, string name)
    {
        if(!items.TryGetValue(name, out var list))
            return new List<string>();

        if(list == null)
            throw new JsonException($"the build's '{name}' items must each have a full path");

        var paths = new List<string>(list.Count);

        foreach(var item in list)
        {
            if(item == null || string.IsNullOrEmpty(item.FullPath))
                throw new JsonException($"the build's '{name}' items must each have a full path");

            paths.Add(ToolchainPaths.Normalize(item.FullPath));
        }

        return paths;
    }

    /// <summary>
    /// The symbols a framework defines by itself (NET11_0_OR_GREATER and the like) are added by a target of the SDK,
    /// not at evaluation.
    /// </summary>
    /// <remarks>
    /// So that target is run too: it only sets properties and compiles nothing. Only a project the build says has no
    /// such target (one not written for the SDK) is asked again without it; any other failure, a time limit included,
    /// stays a failure, so that a list of symbols that is not the build's is never taken for it.
    /// </remarks>
    private ProcessResult RunWithImplicitSymbols(ProjectFile project, string treeFolder, List<string> questions)
    {
        var withTarget = new List<string> { "-t:" + ImplicitSymbolsTarget };

        withTarget.AddRange(questions);
        var result = Run(project, treeFolder, withTarget);

        if(HasNoSuchTarget(result))
            result = Run(project, treeFolder, questions);

        return result;
    }

    private MsBuildAnswerDto Ask(ProjectFile project, string treeFolder, List<string> questions)
    {
        return ReadAnswer(Run(project, treeFolder, questions));
    }

    private ProcessResult Run(ProjectFile project, string treeFolder, List<string> questions)
    {
        var arguments = new List<string> { "msbuild", project.Path, "-nologo" };

        arguments.AddRange(questions);

        return _dotnet.Run(treeFolder, arguments, DotnetTimeLimits.ProjectEvaluation);
    }

    private static bool HasNoSuchTarget(ProcessResult result)
    {
        return result.ExitCode != 0 && !result.TimedOut && (result.Output + result.Error).Contains(MissingTargetError, StringComparison.Ordinal);
    }

    private static MsBuildAnswerDto ReadAnswer(ProcessResult result)
    {
        if(result.ExitCode != 0)
            throw new InvalidOperationException("the build cannot evaluate the project: " + DotnetTool.SummarizeErrors(result));

        var answer = JsonSerializer.Deserialize(result.Output, MsBuildAnswerJsonContext.Default.MsBuildAnswerDto);

        if(answer == null)
            throw new JsonException("the build's answer must be a JSON object");

        return answer;
    }
}