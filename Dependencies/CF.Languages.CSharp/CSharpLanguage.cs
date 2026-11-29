using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Setup;
using CF.Languages.CSharp.Catalog;
using CF.Languages.CSharp.Catalog.Types;
using CF.Languages.CSharp.EditorConfig;
using CF.Languages.CSharp.Fixer;
using CF.Languages.CSharp.Meaning;
using CF.Languages.CSharp.Reader;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp;

/// <summary>
/// The C# language plug-in: its catalog, its reader and its toolchain, its meaning (which the build answers) and the rules of its .editorconfig.
/// </summary>
public sealed class CSharpLanguage : ILanguage
{
    /// <summary>
    /// Creates the plug-in. The toolchain runs the machine's dotnet through the process port and keeps its own files in
    /// the data folder.
    /// </summary>
    /// <param name="processRunner">The process port used to run dotnet commands.</param>
    /// <param name="fileSystem">The file system port used to inspect repository files and SDK folders.</param>
    /// <param name="dataFolder">The data folder where the toolchain stores cached build logs and evidence.</param>
    public CSharpLanguage(IProcessRunner processRunner, IFileSystem fileSystem, IDataFolder dataFolder)
    {
        var toolchain = new CSharpToolchain(processRunner, fileSystem, dataFolder);

        Toolchain = toolchain;
        Meaning = new CSharpMeaningSource(toolchain);
        var dotnet = new DotnetTool(processRunner);

        Fixer = new CSharpFixer(dotnet);
        RepositoryRules = new EditorConfigRules(fileSystem, dotnet);
        DoctorChecks = new IDoctorCheck[] { new SdkDoctorCheck(Name, dotnet, fileSystem), new MeaningDoctorCheck(Name, fileSystem) };
    }

    /// <inheritdoc />
    public string Id
    {
        get { return "csharp"; }
    }

    /// <inheritdoc />
    public string Name
    {
        get { return "C#"; }
    }

    /// <inheritdoc />
    public IArtifactCatalog Catalog { get; } = new CSharpArtifactCatalog();

    /// <inheritdoc />
    public ICodeReader Reader { get; } = new CSharpCodeReader();

    /// <inheritdoc />
    public IToolchain Toolchain { get; }

    /// <inheritdoc />
    public IFixer Fixer { get; }

    /// <inheritdoc />
    public IMeaningSource Meaning { get; }

    /// <inheritdoc />
    public IRepositoryRules RepositoryRules { get; }

    /// <inheritdoc />
    public IReadOnlyList<IDoctorCheck> DoctorChecks { get; }

    /// <inheritdoc />
    public IReadOnlyList<string> FileEndings { get; } = new string[] { ".cs", ".csproj", ".slnx", ".sln" };

    /// <inheritdoc />
    public string FullReviewNote
    {
        get { return "A full review builds them with the repository's .NET SDK."; }
    }

    /// <inheritdoc />
    public IReadOnlyList<SourceExemption> ReadExemptions(CodeFile file)
    {
        return CSharpExemptions.Read(file);
    }

    /// <inheritdoc />
    public bool OwnsFile(string path)
    {
        return path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
            || ProjectFileReader.IsProjectFile(path)
            || ProjectFileReader.IsSolutionFile(path);
    }

    /// <inheritdoc />
    public bool CanHoldArtifact(string path, string artifactType)
    {
        if(ProjectFileReader.IsProjectFile(path))
            return string.CompareOrdinal(artifactType, ProjectType.Name) == 0;

        if(ProjectFileReader.IsSolutionFile(path))
            return string.CompareOrdinal(artifactType, SolutionType.Name) == 0;

        if(path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            return IsCodeArtifact(artifactType);

        return false;
    }

    private static bool IsCodeArtifact(string artifactType)
    {
        return string.CompareOrdinal(artifactType, ProjectType.Name) != 0
            && string.CompareOrdinal(artifactType, SolutionType.Name) != 0;
    }

    /// <inheritdoc />
    public bool ReadsOnlyWithApplicableRules(string path)
    {
        return ProjectFileReader.IsProjectFile(path) || ProjectFileReader.IsSolutionFile(path);
    }
}