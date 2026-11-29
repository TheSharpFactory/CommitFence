using System;
using System.Collections.Generic;
using CF.Core.Code;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// What the facts of one log say, collected while the lines are read.
/// </summary>
/// <remarks>
/// The facts about const fields are joined at the end: the analyzer wrote them one syntax tree at a time, and a field
/// declared in one file is needed by a place in another.
/// </remarks>
internal sealed class FactBatch
{
    private readonly HashSet<string> _needed = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, List<string>> _chains = new Dictionary<string, List<string>>(StringComparer.Ordinal);
    private readonly List<ConstDeclarationFact> _constDeclarations = new List<ConstDeclarationFact>();

    /// <summary>Starts a batch for the facts of the assembly the closing entry names.</summary>
    public FactBatch(string assembly)
    {
        Assembly = assembly;
    }

    /// <summary>The assembly the facts are about.</summary>
    public string Assembly { get; }

    /// <summary>What the declarations are.</summary>
    public List<MeaningDeclaration> Declarations { get; } = new List<MeaningDeclaration>();

    /// <summary>What the names refer to.</summary>
    public List<MeaningUse> Uses { get; } = new List<MeaningUse>();

    /// <summary>The switch statements.</summary>
    public List<SwitchFact> Switches { get; } = new List<SwitchFact>();

    /// <summary>The comparisons with null and the member accesses written with this.</summary>
    public List<ConstructFact> Constructs { get; } = new List<ConstructFact>();

    /// <summary>Takes in a const field declaration.</summary>
    public void AddConstDeclaration(ConstDeclarationFact declaration)
    {
        _constDeclarations.Add(declaration);
    }

    /// <summary>Takes in a const field named where the language needs a constant.</summary>
    public void AddNeeded(string key)
    {
        _needed.Add(key);
    }

    /// <summary>Takes in a const field named in the initializer of another const field.</summary>
    public void AddChain(string holder, string named)
    {
        if(!_chains.TryGetValue(holder, out var names))
        {
            names = new List<string>();
            _chains[holder] = names;
        }

        names.Add(named);
    }

    /// <summary>
    /// Every const field declaration with whether it is needed as a constant: named where a constant is needed, or named
    /// in the initializer of a const field that is needed itself.
    /// </summary>
    public IReadOnlyList<ConstFieldFact> ConstFields()
    {
        var needed = new HashSet<string>(_needed, StringComparer.Ordinal);
        var pending = new Queue<string>(_needed);

        while(pending.Count > 0)
        {
            if(!_chains.TryGetValue(pending.Dequeue(), out var named))
                continue;

            foreach(var key in named)
            {
                if(needed.Add(key))
                    pending.Enqueue(key);
            }
        }

        var facts = new List<ConstFieldFact>();

        foreach(var declaration in _constDeclarations)
        {
            facts.Add(new ConstFieldFact(declaration.File, declaration.Start, IsAnyNeeded(declaration, needed)));
        }

        return facts;
    }

    private static bool IsAnyNeeded(ConstDeclarationFact declaration, HashSet<string> needed)
    {
        foreach(var key in declaration.Keys)
        {
            if(needed.Contains(key))
                return true;
        }

        return false;
    }
}