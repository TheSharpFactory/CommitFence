using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The answers for a tree, laid out to be found by file: the declarations by where they start, and the uses of each
/// file.
/// </summary>
internal sealed class MeaningIndex
{
    private static readonly IReadOnlyList<MeaningUse> _noUses = new List<MeaningUse>();

    private readonly Dictionary<string, Dictionary<LineColumn, MeaningDeclaration>> _declarations = new Dictionary<string, Dictionary<LineColumn, MeaningDeclaration>>(ToolchainPaths.Comparer);
    private readonly Dictionary<string, List<MeaningUse>> _uses = new Dictionary<string, List<MeaningUse>>(ToolchainPaths.Comparer);
    private readonly SwitchFacts _switches;
    private readonly ConstructFacts _constructs;
    private readonly ConstFieldFacts _constFields;
    private readonly ProjectFacts _projects;
    private readonly CompilerWarningFacts _compilerWarnings;

    public MeaningIndex(MeaningAnswers answers)
    {
        _switches = SwitchFacts.For(answers);
        _constructs = ConstructFacts.For(answers);
        _constFields = ConstFieldFacts.For(answers);
        _projects = ProjectFacts.For(answers);
        _compilerWarnings = CompilerWarningFacts.For(answers);

        foreach(var declaration in answers.Declarations)
        {
            AddDeclaration(declaration);
        }

        foreach(var use in answers.Uses)
        {
            AddUse(use);
        }
    }

    /// <summary>
    /// The declaration of this kind that starts here in the file, or nothing when no part of the build compiled it.
    /// </summary>
    public MeaningDeclaration FindDeclaration(string file, SourceSpan span, string kind)
    {
        if(!_declarations.TryGetValue(file, out var inFile))
            return null;

        if(!inFile.TryGetValue(new LineColumn(span.StartLine, span.StartColumn), out var declaration))
            return null;

        if(declaration == null || string.CompareOrdinal(declaration.Kind, kind) != 0)
            return null;

        return declaration;
    }

    public IReadOnlyList<MeaningUse> FindUses(string file)
    {
        return _uses.TryGetValue(file, out var uses) ? uses : _noUses;
    }

    /// <summary>
    /// The kinds of the expression switched on, one for each distinct kind the builds gave, or nothing if the statement is
    /// absent from the build.
    /// </summary>
    public IReadOnlyList<string> FindSwitchKinds(string file, SourceSpan span)
    {
        return _switches == null ? Array.Empty<string>() : _switches.FindKinds(file, span);
    }

    /// <summary>
    /// What the builds say of the construct of this kind that starts here, one word for each distinct answer, or nothing
    /// when no build compiled it.
    /// </summary>
    public IReadOnlyList<string> FindConstructValues(string file, SourceSpan span, string kind)
    {
        return _constructs == null ? Array.Empty<string>() : _constructs.Find(file, span, kind);
    }

    /// <summary>Whether the const field declaration that starts here is needed as a constant, or null when no build compiled it.</summary>
    public bool? FindNeededAsConstant(string file, SourceSpan span)
    {
        if(_constFields == null)
            return null;

        return _constFields.FindNeeded(file, span);
    }

    /// <summary>The evaluated MSBuild facts for this project file, or null when not evaluated.</summary>
    public ProjectFact FindProject(string file)
    {
        if(_projects == null)
            return null;

        return _projects.Find(file);
    }

    /// <summary>The warnings the compiler gave on a file, or none when no build answered for it.</summary>
    public IReadOnlyList<CompilerWarningFact> FindCompilerWarnings(string file)
    {
        return _compilerWarnings == null ? Array.Empty<CompilerWarningFact>() : _compilerWarnings.Find(file);
    }

    private void AddDeclaration(MeaningDeclaration declaration)
    {
        if(!_declarations.TryGetValue(declaration.File, out var inFile))
        {
            inFile = new Dictionary<LineColumn, MeaningDeclaration>();
            _declarations[declaration.File] = inFile;
        }

        inFile.TryAdd(new LineColumn(declaration.Start.Line, declaration.Start.Column), declaration);
    }

    private void AddUse(MeaningUse use)
    {
        if(!_uses.TryGetValue(use.File, out var inFile))
        {
            inFile = new List<MeaningUse>();
            _uses[use.File] = inFile;
        }

        inFile.Add(use);
    }
}