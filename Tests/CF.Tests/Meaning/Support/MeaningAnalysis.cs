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
    public string Assembly { get; init; }

    public string TreeFolder { get; init; }

    /// <summary>
    /// The text of each source file, by its path relative to the tree.
    /// </summary>
    public IReadOnlyDictionary<string, string> Sources { get; init; }

    public Compilation Compilation { get; init; }

    public IReadOnlyList<string> Facts { get; init; }

    public string Closing { get; init; }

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
            log.Result("CFM001", "note", fact);
        }

        return (withClosing ? log.Result("CFM999", "note", Closing) : log).ToString();
    }
}