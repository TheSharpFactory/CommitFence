using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis;

/// <summary>
/// Answers what the code of one unit means, from its files on disk, from a file's text the caller read, or from a fragment
/// of text, with no build and no file written. The facts of different files may be asked for at the same time.
/// </summary>
/// <remarks>
/// The files are read once, when the analysis is made, and the compiler's workspace holds them in memory. A file that
/// is changed on disk afterwards is not read again: make a new analysis.
/// </remarks>
internal sealed class ProjectAnalysis : IDisposable
{
    private static string GlobalUsingsFile { get; } = "GlobalUsings.g.cs";

    private static string LineBreak { get; } = "\n";

    private readonly AdhocWorkspace _workspace;
    private readonly ProjectId _projectId;
    private readonly HashSet<string> _files;
    private readonly Dictionary<string, SyntaxTree> _trees;
    private readonly Lazy<Compilation> _compilation;

    /// <summary>
    /// Reads the files and the references of the project. Nothing is compiled until a file is asked about.
    /// </summary>
    /// <param name="source">What the project is made of.</param>
    public ProjectAnalysis(ProjectSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _files = new HashSet<string>(FilePaths.Comparer());
        _trees = new Dictionary<string, SyntaxTree>(FilePaths.Comparer());
        _compilation = new Lazy<Compilation>(Compile);
        _projectId = ProjectId.CreateNewId();
        _workspace = new AdhocWorkspace();

        if(source.Fragment != null)
            FragmentFile = "Fragment.cs";

        _workspace.AddProject(MakeProject(source));
    }

    /// <summary>
    /// The name that stands for the fragment of text in <see cref="ProjectSource.Fragment" />, where the source has one.
    /// </summary>
    public string FragmentFile { get; }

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

    /// <summary>
    /// How the project reads every file of C#: the language version and the symbols defined. A syntax check that must agree
    /// with the compilation reads with the same options.
    /// </summary>
    /// <param name="symbols">The preprocessor symbols defined.</param>
    /// <returns>The options the files of a project are parsed with.</returns>
    public static CSharpParseOptions ParseOptionsOf(IReadOnlyList<string> symbols)
    {
        return new CSharpParseOptions(LanguageVersion.Preview, DocumentationMode.Parse, SourceCodeKind.Regular, symbols);
    }

    private ProjectInfo MakeProject(ProjectSource source)
    {
        var documents = new List<DocumentInfo>(source.Files.Count + 3);
        var references = new List<MetadataReference>(source.References.Count);

        foreach(var file in source.Files)
        {
            var path = Path.GetFullPath(file);

            _files.Add(path);
            documents.Add(MakeDocument(path, File.ReadAllText(path), SourceCodeKind.Regular));
        }

        if(source.CapturedFile != null)
            documents.Add(CapturedDocument(source.CapturedFile, source.CapturedText));

        if(FragmentFile != null)
        {
            _files.Add(FragmentFile);
            documents.Add(MakeDocument(FragmentFile, source.Fragment, source.FragmentKind));
        }

        if(source.GlobalUsings.Count > 0)
            documents.Add(GlobalUsingsDocument(source.GlobalUsings));

        foreach(var reference in source.References)
        {
            references.Add(LoadedReferences.Of(reference));
        }

        return ProjectInfo.Create(
            _projectId,
            VersionStamp.Create(),
            source.Name,
            source.Name,
            LanguageNames.CSharp,
            compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary).WithAllowUnsafe(true),
            parseOptions: ParseOptionsOf(source.Symbols),
            documents: documents,
            metadataReferences: references);
    }

    /// <summary>
    /// The global namespace of the code as the project now holds it, with the reference assemblies: the declarations are read
    /// and no method body is bound. The compilation is the one the files are asked about later, so the code is not read twice.
    /// </summary>
    /// <returns>The global namespace.</returns>
    public INamespaceSymbol Declarations()
    {
        var project = _workspace.CurrentSolution.GetProject(_projectId);

        return project.GetCompilationAsync().GetAwaiter().GetResult().GlobalNamespace;
    }

    /// <summary>
    /// Adds the global usings a build adds to every file, before any file is asked about. The compilation made for
    /// <see cref="Declarations" /> is kept and the usings are added to it.
    /// </summary>
    /// <param name="lines">The global usings, each one line of C#; none adds nothing.</param>
    /// <exception cref="InvalidOperationException">A file was already asked about.</exception>
    public void AddGlobalUsings(IReadOnlyList<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        if(_compilation.IsValueCreated)
            throw new InvalidOperationException("The global usings are added before any file is asked about.");

        if(lines.Count > 0)
            _workspace.AddDocument(GlobalUsingsDocument(lines));
    }

    /// <summary>
    /// Makes the compilation on the calling thread, once, so that the files asked about from other threads find it made and no
    /// thread waits for another to make it.
    /// </summary>
    public void MakeCompilation()
    {
        // asking for the compilation makes it, on this thread
        _compilation.Value.GetType();
    }

    // the global usings are read with the code and are not a file of the project: no file is asked about by this name
    private DocumentInfo GlobalUsingsDocument(IReadOnlyList<string> lines)
    {
        return MakeDocument(GlobalUsingsFile, string.Join(LineBreak, lines), SourceCodeKind.Regular);
    }

    // the text the caller read is the file at its full path, read as any file of the project is: the disk is not looked at
    private DocumentInfo CapturedDocument(string file, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var path = Path.GetFullPath(file);

        _files.Add(path);

        return MakeDocument(path, text, SourceCodeKind.Regular);
    }

    private DocumentInfo MakeDocument(string path, string code, SourceCodeKind kind)
    {
        var text = SourceText.From(code, Encoding.UTF8);

        return DocumentInfo.Create(
            DocumentId.CreateNewId(_projectId),
            Path.GetFileName(path),
            sourceCodeKind: kind,
            loader: TextLoader.From(TextAndVersion.Create(text, VersionStamp.Create(), path)),
            filePath: path);
    }

    /// <summary>
    /// What the compiler says of one file of the project.
    /// </summary>
    /// <param name="file">A file of the project, as the project names it.</param>
    /// <returns>The semantic model of the file's syntax tree.</returns>
    /// <exception cref="ArgumentException">The file is not one of the project's files.</exception>
    public SemanticModel ModelOf(string file)
    {
        var tree = TreeOf(file);

        return _compilation.Value.GetSemanticModel(tree);
    }

    /// <summary>
    /// The syntax tree of one file of the project: the one its semantic model reads. The compilation is made when it is not
    /// yet.
    /// </summary>
    /// <param name="file">A file of the project, as the project names it.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="ArgumentException">The file is not one of the project's files.</exception>
    public SyntaxTree TreeOf(string file)
    {
        ArgumentNullException.ThrowIfNull(file);

        var path = FullPathOf(file);

        if(!_files.Contains(path))
            throw new ArgumentException("The file is not one of the project's files: " + file, nameof(file));

        MakeCompilation();

        return _trees[path];
    }

    // The name of the fragment is not a path on disk: it stays as it is.
    private string FullPathOf(string file)
    {
        if(FragmentFile != null && FilePaths.Comparer().Equals(file, FragmentFile))
            return FragmentFile;

        return Path.GetFullPath(file);
    }

    // Runs once, whichever thread asks first: the others wait for it.
    private Compilation Compile()
    {
        var project = _workspace.CurrentSolution.GetProject(_projectId);
        var compilation = project.GetCompilationAsync().GetAwaiter().GetResult();

        foreach(var tree in compilation.SyntaxTrees)
        {
            _trees[tree.FilePath] = tree;
        }

        return compilation;
    }
}