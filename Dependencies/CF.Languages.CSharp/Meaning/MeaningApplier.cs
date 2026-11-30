using System.Collections.Generic;
using System.Linq;
using CF.Analysis.Catalog;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using CF.Languages.CSharp.Catalog.Types;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// Turns what the build said into the meaning properties of the artifacts the reader found, and into the artifacts that
/// only meaning knows.
/// </summary>
/// <remarks>
/// A class or a method that no part of the build compiled (code switched off by a symbol of another framework, or a
/// file that no project compiles) is left out: nothing true can be said of it. So are a switch, a null comparison, a this
/// access and a const field that no part compiled. When the builds of one file disagree about a switch, a null
/// comparison or a this access, there is one artifact for each answer, so that a rule judges each build.
/// </remarks>
internal sealed partial class MeaningApplier
{
    private readonly MeaningIndex _index;

    public MeaningApplier(MeaningIndex index)
    {
        _index = index;
    }

    public IReadOnlyList<Artifact> Apply(CodeFile file, IReadOnlyList<Artifact> artifacts)
    {
        var result = new List<Artifact>();
        var replaced = new Dictionary<Artifact, Artifact>();

        foreach(var artifact in artifacts)
        {
            var enriched = Enrich(file, artifact, replaced);

            if(enriched.Count == 0)
                continue;

            replaced[artifact] = enriched[0];
            result.AddRange(enriched);
        }

        result.AddRange(CreateUsages(file));
        result.AddRange(CreateCompilerWarnings(file));
        return result;
    }

    /// <summary>The artifact with its meaning properties: one for each answer the builds gave, or none when no build compiled it.</summary>
    private List<Artifact> Enrich(CodeFile file, Artifact artifact, Dictionary<Artifact, Artifact> replaced)
    {
        var parent = artifact.Parent != null && replaced.TryGetValue(artifact.Parent, out var newParent) ? newParent : artifact.Parent;
        var enriched = new List<Artifact>();

        foreach(var extra in FindMeaningAnswers(file, artifact))
        {
            enriched.Add(new Artifact
            {
                Type = artifact.Type,
                Language = artifact.Language,
                File = artifact.File,
                Span = artifact.Span,
                Parent = parent,
                Properties = artifact.Properties.Concat(extra).ToList(),
                Reach = artifact.Reach
            });
        }

        return enriched;
    }

    /// <summary>The meaning properties of the artifact for each distinct answer of the builds, in a fixed order.</summary>
    private List<List<Property>> FindMeaningAnswers(CodeFile file, Artifact artifact)
    {
        if(artifact.Type == SwitchStatementType.Name)
            return FindSwitchAnswers(file, artifact);

        if(artifact.Type == ConstructType.Name)
            return FindConstructAnswers(file, artifact);

        var answers = new List<List<Property>>();
        var only = FindMeaningProperties(file, artifact);

        if(only != null)
            answers.Add(only);

        return answers;
    }

    private List<Property> FindMeaningProperties(CodeFile file, Artifact artifact)
    {
        if(artifact.Type == CSharpNames.Class)
            return FindClassProperties(file, artifact);

        if(artifact.Type == CSharpNames.Method)
            return FindMethodProperties(file, artifact);

        if(artifact.Type == ProjectType.Name)
            return FindProjectProperties(file);

        if(artifact.Type == FieldType.Field)
            return FindFieldProperties(file, artifact);

        return new List<Property>();
    }

    private List<Property> FindClassProperties(CodeFile file, Artifact artifact)
    {
        var declaration = _index.FindDeclaration(file.Path, artifact.Span, "class");

        if(declaration == null)
            return null;

        return new List<Property> { Text(CSharpNames.DeclaredAccess, declaration.Access) };
    }

    private List<Property> FindMethodProperties(CodeFile file, Artifact artifact)
    {
        var declaration = _index.FindDeclaration(file.Path, artifact.Span, "method");

        if(declaration == null)
            return null;

        return new List<Property>
        {
            Text(CSharpNames.DeclaredAccess, declaration.Access),
            Text(CSharpNames.ContainingTypeDeclaredAccess, declaration.ContainerAccess)
        };
    }

    private List<Artifact> CreateUsages(CodeFile file)
    {
        var usages = new List<Artifact>();

        foreach(var use in _index.FindUses(file.Path))
        {
            foreach(var place in use.Places)
            {
                usages.Add(CreateUsage(file, use, place));
            }
        }

        return usages;
    }

    private List<List<Property>> FindSwitchAnswers(CodeFile file, Artifact artifact)
    {
        var answers = new List<List<Property>>();

        foreach(var kind in _index.FindSwitchKinds(file.Path, artifact.Span))
        {
            answers.Add(new List<Property> { Text(SwitchStatementType.GoverningKind, kind) });
        }

        return answers;
    }

    private static Artifact CreateUsage(CodeFile file, MeaningUse use, SourcePoint place)
    {
        var detail = UseDetails.Find(place);
        var properties = new List<Property>
        {
            Text(CSharpNames.Target, use.Used),
            Text(CSharpNames.TargetType, use.UsedType),
            Text(CSharpNames.TargetAssembly, use.UsedAssembly),
            Text(UsageType.WrittenName, WrittenUseNames.Find(place)),
            Flag(UsageType.IsCall, detail.IsCall),
            Text(UsageType.TypeArguments, detail.TypeArguments),
            Text(UsageType.PassedParameterTypes, detail.PassedParameterTypes)
        };

        var span = new SourceSpan(place.Line, place.Column, place.Line, place.Column);

        return new Artifact
        {
            Type = CSharpNames.Usage,
            Language = file.Language,
            File = file.Path,
            Span = span,
            Properties = properties,
            Reach = ArtifactReach.OfSpan(span)
        };
    }

    private static Property Text(string name, string value)
    {
        return new Property(name, PropertyKind.Meaning, PropertyValue.FromText(value));
    }

    private static Property Flag(string name, bool value)
    {
        return new Property(name, PropertyKind.Meaning, PropertyValue.FromBoolean(value));
    }
}