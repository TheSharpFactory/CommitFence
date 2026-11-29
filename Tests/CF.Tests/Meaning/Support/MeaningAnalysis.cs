using System.Collections.Generic;
using CF.Tests.Toolchain.Support;
using Microsoft.CodeAnalysis;

namespace CF.Tests.Meaning.Support;

/// <summary>
/// One project compiled in memory with the analyzer of CommitFence: the facts it wrote and its closing entry, as a build of
/// the team's compiler would put them into its log.
/// </summary>
internal sealed class MeaningAnalysis
{
    public MeaningAnalysis(string assembly, string treeFolder, IReadOnlyDictionary<string, string> sources, Compilation compilation, IReadOnlyList<string> facts, string closing)
    {
        Assembly = assembly;
        TreeFolder = treeFolder;
        Sources = sources;
        Compilation = compilation;
        Facts = facts;
        Closing = closing;
    }

    public string Assembly { get; }

    public string TreeFolder { get; }

    /// <summary>
    /// The text of each source file, by its path relative to the tree.
    /// </summary>
    public IReadOnlyDictionary<string, string> Sources { get; }

    public Compilation Compilation { get; }

    public IReadOnlyList<string> Facts { get; }

    public string Closing { get; }

    public string PartKey
    {
        get { return Assembly + "/" + Assembly + ".csproj|net11.0"; }
    }

    /// <summary>
    /// What the build's log of this project holds: every fact and the closing entry, or only the facts when the closing
    /// entry is left out.
    /// </summary>
    public string LogText(bool withClosing)
    {
        var log = new SarifLogText();

        foreach(var fact in Facts)
        {
            log.Result("CFM001", "note", fact, null, 0, 0);
        }

        return (withClosing ? log.Result("CFM999", "note", Closing, null, 0, 0) : log).ToString();
    }
}