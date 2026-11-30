using System.Collections.Generic;
using System.Threading;
using CF.Analysis.Facts;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Reader;

/// <summary>
/// Walks the syntax tree and makes artifacts. The parent of an artifact is the nearest artifact around it. This file holds
/// what every artifact type shares; each type is visited in a partial file of its own, named ArtifactWalker.&lt;Type&gt;.cs.
/// </summary>
internal sealed partial class ArtifactWalker : CSharpSyntaxWalker
{
    private readonly CodeFile _file;
    private readonly SourceLines _lines;
    private readonly string _namedPath;
    private readonly string _projectFolder;
    private readonly List<Artifact> _artifacts = new List<Artifact>();
    private readonly Stack<Artifact> _parents = new Stack<Artifact>();

    /// <summary>
    /// A walker that reads the syntax alone: no meaning property and no usage artifact. The file's own path names the file.
    /// </summary>
    public ArtifactWalker(CodeFile file, SourceLines lines)
    {
        _file = file;
        _lines = lines;
        _namedPath = file.Path;
    }

    /// <summary>
    /// A walker that is given what the compiler says, and so also writes the meaning properties and the usage artifacts.
    /// </summary>
    public ArtifactWalker(WalkRequest request)
    {
        _file = request.File;
        _lines = request.Lines;
        _namedPath = request.NamedPath;
        _projectFolder = request.ProjectFolder;
        _model = request.Model;
        _joinsConstFields = request.JoinsConstFields;
        _collector = new UseCollector(request.Model, CancellationToken.None);
    }

    public IReadOnlyList<Artifact> Artifacts
    {
        get { return _artifacts; }
    }

    /// <summary>
    /// Called once for a file that has preprocessor directives, before its members are visited. Nothing happens until a
    /// partial file implements it.
    /// </summary>
    private partial void VisitDirectives(CompilationUnitSyntax node);

    /// <summary>
    /// Adds an artifact whose parent is the nearest artifact around it, and makes it the parent of what is inside it. The
    /// caller pops it when it is done with the node.
    /// </summary>
    private void Enter(string type, SyntaxNode node, IReadOnlyList<Property> properties, ArtifactReach reach)
    {
        var artifact = Add(type, properties, reach);

        _parents.Push(artifact);
    }

    /// <summary>
    /// Adds an artifact whose parent is the nearest artifact around it, without making it a parent: for many small
    /// artifacts inside a method.
    /// </summary>
    public void AddLeaf(string type, SyntaxNode node, IReadOnlyList<Property> properties, ArtifactReach reach)
    {
        Add(type, properties, reach);
    }

    private Artifact Add(string type, IReadOnlyList<Property> properties, ArtifactReach reach)
    {
        var parent = _parents.Count == 0 ? null : _parents.Peek();
        var artifact = new Artifact
        {
            Type = type,
            Language = _file.Language,
            File = _file.Path,
            Span = reach.Own,
            Parent = parent,
            Properties = properties,
            Reach = reach
        };

        _artifacts.Add(artifact);
        return artifact;
    }
}