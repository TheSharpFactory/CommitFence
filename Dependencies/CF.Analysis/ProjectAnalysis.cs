using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using CF.Analysis.Facts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis;

/// <summary>
/// Answers what the code of one project means, from its files on disk, with no build and no file written.
/// </summary>
/// <remarks>
/// The files are read once, when the analysis is made, and the compiler's workspace holds them in memory. A file that
/// is changed on disk afterwards is not read again: make a new analysis.
/// </remarks>
public sealed class ProjectAnalysis : IDisposable
{
    private readonly AdhocWorkspace _workspace;
    private readonly ProjectId _projectId;
    private readonly HashSet<string> _files;
    private readonly Dictionary<string, SyntaxTree> _trees;
    private Compilation _compilation;

    /// <summary>
    /// Reads the files and the references of the project. Nothing is compiled until a file is asked about.
    /// </summary>
    /// <param name="source">What the project is made of.</param>
    public ProjectAnalysis(ProjectSource source)
    {
        if(source == null)
            throw new ArgumentNullException(nameof(source));

        _files = new HashSet<string>(PathComparer());
        _trees = new Dictionary<string, SyntaxTree>(PathComparer());
        _projectId = ProjectId.CreateNewId();
        _workspace = new AdhocWorkspace();
        _workspace.AddProject(MakeProject(source));
    }

    /// <summary>
    /// The fact lines of one file of the project.
    /// </summary>
    /// <param name="file">A file of the project, as the project names it.</param>
    /// <returns>One line for each fact that the code of the file states.</returns>
    /// <exception cref="ArgumentException">The file is not one of the project's files.</exception>
    public IReadOnlyList<string> FactsOf(string file)
    {
        var model = ModelOf(file);

        return FactCollector.Collect(model, CancellationToken.None);
    }

    /// <summary>
    /// The compiler's errors in one file of the project.
    /// </summary>
    /// <remarks>
    /// A file with an error is not fully judged: a name the compiler could not resolve gives no fact. An empty list
    /// means the facts of the file are complete.
    /// </remarks>
    /// <param name="file">A file of the project, as the project names it.</param>
    /// <returns>The id and the message of each error, in English; empty when the file has none.</returns>
    /// <exception cref="ArgumentException">The file is not one of the project's files.</exception>
    public IReadOnlyList<string> ErrorsOf(string file)
    {
        var model = ModelOf(file);
        var errors = new List<string>();

        foreach(var diagnostic in model.GetDiagnostics())
        {
            if(diagnostic.Severity == DiagnosticSeverity.Error)
                errors.Add(diagnostic.Id + ": " + diagnostic.GetMessage(CultureInfo.InvariantCulture));
        }

        return errors;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _workspace.Dispose();
    }

    // File paths are compared without regard to case where the file system does not tell them apart (Windows).
    private static StringComparer PathComparer()
    {
        if(OperatingSystem.IsWindows())
            return StringComparer.OrdinalIgnoreCase;

        return StringComparer.Ordinal;
    }

    private ProjectInfo MakeProject(ProjectSource source)
    {
        var documents = new List<DocumentInfo>(source.Files.Count);
        var references = new List<MetadataReference>(source.References.Count);

        foreach(var file in source.Files)
        {
            var path = Path.GetFullPath(file);

            _files.Add(path);
            documents.Add(MakeDocument(path));
        }

        foreach(var reference in source.References)
        {
            references.Add(MetadataReference.CreateFromFile(reference));
        }

        return ProjectInfo.Create(
            _projectId,
            VersionStamp.Create(),
            source.Name,
            source.Name,
            LanguageNames.CSharp,
            compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
            parseOptions: new CSharpParseOptions(LanguageVersion.Preview, DocumentationMode.Parse, SourceCodeKind.Regular, source.Symbols),
            documents: documents,
            metadataReferences: references);
    }

    private DocumentInfo MakeDocument(string path)
    {
        var text = SourceText.From(File.ReadAllText(path), Encoding.UTF8);

        return DocumentInfo.Create(
            DocumentId.CreateNewId(_projectId),
            Path.GetFileName(path),
            loader: TextLoader.From(TextAndVersion.Create(text, VersionStamp.Create(), path)),
            filePath: path);
    }

    private SemanticModel ModelOf(string file)
    {
        if(file == null)
            throw new ArgumentNullException(nameof(file));

        var path = Path.GetFullPath(file);

        if(!_files.Contains(path))
            throw new ArgumentException("The file is not one of the project's files: " + file, nameof(file));

        var compilation = Compile();

        return compilation.GetSemanticModel(_trees[path]);
    }

    private Compilation Compile()
    {
        if(_compilation != null)
            return _compilation;

        var project = _workspace.CurrentSolution.GetProject(_projectId);

        _compilation = project.GetCompilationAsync().GetAwaiter().GetResult();

        foreach(var tree in _compilation.SyntaxTrees)
        {
            _trees[tree.FilePath] = tree;
        }

        return _compilation;
    }
}