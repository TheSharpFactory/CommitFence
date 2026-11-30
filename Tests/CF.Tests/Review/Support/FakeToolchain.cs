using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using CF.Core.Changes;
using CF.Core.Code;

namespace CF.Tests.Review.Support;

/// <summary>
/// A toolchain that answers what the test gives it and counts the builds it was asked for.
/// </summary>
internal sealed class FakeToolchain : IToolchain
{
    private readonly Lock _syncRoot = new Lock();
    private readonly List<ToolchainRequest> _requests = new List<ToolchainRequest>();

    /// <summary>
    /// The tree folders the toolchain was told to forget, in order.
    /// </summary>
    public List<string> Forgotten { get; } = new List<string>();

    /// <summary>
    /// The answer of a build; with nothing set, a build that found nothing and covered nothing.
    /// </summary>
    public Func<ToolchainRequest, ToolchainResult> Answer { get; set; }

    public IReadOnlyList<ToolchainRequest> Requests
    {
        get
        {
            lock(_syncRoot)
            {
                return _requests.ToList();
            }
        }
    }

    public IReadOnlyList<ChangedFile> FilesOfConcern(string treeFolder, IReadOnlyList<ChangedFile> files)
    {
        var concerned = new List<ChangedFile>();

        foreach(var file in files)
        {
            // File extensions may vary in case on Windows paths.
            if(file.Path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                concerned.Add(file);
        }

        return concerned;
    }

    public bool IsProjectFile(string path)
    {
        // File extensions may vary in case on Windows paths.
        return path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
    }

    public ToolchainResult Run(ToolchainRequest request)
    {
        lock(_syncRoot)
        {
            _requests.Add(request);
        }

        return Answer != null ? Answer(request) : Nothing();
    }

    public void Forget(string treeFolder)
    {
        Forgotten.Add(treeFolder);
    }

    public static ToolchainResult Nothing()
    {
        return new ToolchainResult
        {
            Findings = new List<Core.Findings.Finding>(),
            Coverage = new List<Core.Findings.Coverage>(),
            Notes = new List<string>(),
            Meaning = CompleteAnswers(),
            Readings = new List<FileReading>()
        };
    }

    public static MeaningAnswers CompleteAnswers()
    {
        return new MeaningAnswers
        {
            Language = "csharp",
            Declarations = new List<MeaningDeclaration>(),
            Uses = new List<MeaningUse>(),
            Parts = new List<string>(),
            Gaps = new List<string>(),
            FailedBuilds = new List<string>(),
            TreeAssemblies = new List<string>()
        };
    }
}