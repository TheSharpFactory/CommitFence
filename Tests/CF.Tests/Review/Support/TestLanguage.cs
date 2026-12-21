using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Setup;
using CF.Languages.CSharp.Catalog;
using CF.Languages.CSharp.Reader;

namespace CF.Tests.Review.Support;

/// <summary>
/// The C# language with its real catalog and reader, and a toolchain that answers what the test says.
/// </summary>
internal sealed class TestLanguage : ILanguage
{
    public TestLanguage(FakeToolchain toolchain = null)
    {
        Toolchain = toolchain;
    }

    public string Id
    {
        get { return "csharp"; }
    }

    public string Name
    {
        get { return "C#"; }
    }

    public IArtifactCatalog Catalog { get; } = new CSharpArtifactCatalog();

    public ICodeReader Reader { get; } = new CSharpCodeReader();

    public IToolchain Toolchain { get; }

    public IRepositoryRules RepositoryRules
    {
        get { return null; }
    }

    public IReadOnlyList<string> FileEndings { get; } = new string[] { ".cs" };

    public string FullReviewNote
    {
        get { return null; }
    }

    public IReadOnlyList<IDoctorCheck> DoctorChecks { get; } = Array.Empty<IDoctorCheck>();

    public bool OwnsFile(string path)
    {
        return path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
    }

    public bool CanHoldArtifact(string path, string artifactType)
    {
        return OwnsFile(path);
    }

    public bool ReadsOnlyWithApplicableRules(string path)
    {
        return false;
    }

    public IReadOnlyList<SourceExemption> ReadExemptions(CodeFile file)
    {
        return CSharpExemptions.Read(file.Content);
    }
}