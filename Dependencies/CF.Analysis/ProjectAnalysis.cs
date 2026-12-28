using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis;

/// <summary>
/// Answers what the code of one unit means, from its files on disk, from a file's text the caller read, or from a fragment
/// of text, with no build and no file written. The facts of different files may be asked for at the same time.
/// </summary>
/// <remarks>
/// The files are read once, when the analysis is made, and held in memory. A file that is changed on disk
/// afterwards is not read again: make a new analysis.
/// </remarks>
internal sealed class ProjectAnalysis
{
    private static string GlobalUsingsFile { get; } = "GlobalUsings.g.cs";

    private static string LineBreak { get; } = "\n";

    private readonly string _name;
    private readonly CSharpParseOptions _parseOptions;
    private readonly SourceCodeKind _fragmentKind;
    private readonly List<string> _paths;
    private readonly List<SourceText> _texts;
    private readonly SyntaxTree[] _read;
    private readonly List<MetadataReference> _references;
    private readonly HashSet<string> _files;
    private readonly Dictionary<string, SyntaxTree> _trees;
    private readonly Lazy<Compilation> _compilation;

    // the code as the project now holds it: the global usings added later go into it, before any file is asked about
    private Lazy<CSharpCompilation> _code;

    /// <summary>
    /// Reads the files and the references of the project. Nothing is compiled until a file is asked about.
    /// </summary>
    /// <param name="source">What the project is made of.</param>
    public ProjectAnalysis(ProjectSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _name = source.Name;
        _parseOptions = ParseOptionsOf(source.Symbols);
        _fragmentKind = source.FragmentKind;
        _paths = new List<string>(source.Files.Count + 3);
        _texts = new List<SourceText>(source.Files.Count + 3);
        _files = new HashSet<string>(FilePaths.Comparer());
        _trees = new Dictionary<string, SyntaxTree>(FilePaths.Comparer());
        _code = new Lazy<CSharpCompilation>(ReadCode);
        _compilation = new Lazy<Compilation>(Compile);

        if(source.Fragment != null)
            FragmentFile = "Fragment.cs";

        ReadSources(source);
        _read = new SyntaxTree[_texts.Count];
        _references = ReferencesOf(source);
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

    // every text is read here, in the order the compilation keeps: the files, the captured file, the fragment, the global usings
    private void ReadSources(ProjectSource source)
    {
        foreach(var file in source.Files)
        {
            var path = Path.GetFullPath(file);

            AddSource(path, File.ReadAllText(path));
        }

        if(source.CapturedFile != null)
            AddCaptured(source.CapturedFile, source.CapturedText);

        if(FragmentFile != null)
            AddSource(FragmentFile, source.Fragment);

        // the global usings are read with the code and are not a file of the project: no file is asked about by this name
        if(source.GlobalUsings.Count > 0)
        {
            _paths.Add(GlobalUsingsFile);
            _texts.Add(TextOf(string.Join(LineBreak, source.GlobalUsings)));
        }
    }

    private void AddSource(string path, string code)
    {
        _files.Add(path);
        _paths.Add(path);
        _texts.Add(TextOf(code));
    }

    // the text the caller read is the file at its full path, read as any file of the project is: the disk is not looked at
    private void AddCaptured(string file, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        AddSource(Path.GetFullPath(file), text);
    }

    private static SourceText TextOf(string code)
    {
        return SourceText.From(code, Encoding.UTF8);
    }

    private static List<MetadataReference> ReferencesOf(ProjectSource source)
    {
        var references = new List<MetadataReference>(source.References.Count);

        foreach(var reference in source.References)
        {
            references.Add(LoadedReferences.Of(reference));
        }

        return references;
    }

    /// <summary>
    /// The global namespace of the code as the project now holds it, with the reference assemblies: the declarations are read
    /// and no method body is bound. The compilation is the one the files are asked about later, so the code is not read twice.
    /// </summary>
    /// <returns>The global namespace.</returns>
    public INamespaceSymbol Declarations()
    {
        return _code.Value.GlobalNamespace;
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

        if(lines.Count == 0)
            return;

        var usings = CSharpSyntaxTree.ParseText(TextOf(string.Join(LineBreak, lines)), _parseOptions, GlobalUsingsFile);
        var code = _code.Value.AddSyntaxTrees(usings);

        _code = new Lazy<CSharpCompilation>(code);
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

    // reads the sources as C#, the files of a folder side by side; no name is resolved yet
    private CSharpCompilation ReadCode()
    {
        if(_files.Count > 1)
        {
            Parallel.For(0, _read.Length, ReadOne);
        }
        else
        {
            for(var i = 0; i < _read.Length; i++)
            {
                ReadOne(i);
            }
        }

        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary).WithAllowUnsafe(true);

        return CSharpCompilation.Create(_name, _read, _references, options);
    }

    private void ReadOne(int i)
    {
        _read[i] = CSharpSyntaxTree.ParseText(_texts[i], OptionsOf(_paths[i]), _paths[i]);
    }

    // only the fragment may be a script
    private CSharpParseOptions OptionsOf(string path)
    {
        if(ReferenceEquals(path, FragmentFile))
            return _parseOptions.WithKind(_fragmentKind);

        return _parseOptions;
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
        var compilation = _code.Value;

        foreach(var tree in compilation.SyntaxTrees)
        {
            _trees[tree.FilePath] = tree;
        }

        return compilation;
    }
}