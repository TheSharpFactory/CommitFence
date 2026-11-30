using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CF.Core.Code;
using CF.Core.Texts;
using CF.Languages.CSharp.Catalog.Types;
using CF.Languages.CSharp.Reader;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// Turns the notes of the meaning analyzer in one compiler log into facts, after checking them against the closing
/// entry.
/// </summary>
/// <remarks>
/// The check is that there is exactly one closing entry, in the format this version reads, and its count and checksum
/// are those of the facts found. A log without it, or cut short, is not evidence.
/// </remarks>
internal sealed class MeaningFactReader
{
    private static string FormatVersion { get; } = "4";
    private static string ClosingLabel { get; } = "END";
    private static int ClosingFields { get; } = 6;
    private static int DeclarationFields { get; } = 8;
    private static int UseFields { get; } = 14;
    private static int SwitchFields { get; } = 5;
    private static int ConstructFields { get; } = 5;
    private static int ConstDeclarationFields { get; } = 5;
    private static int NeededFields { get; } = 3;
    private static int ChainFields { get; } = 4;

    private readonly string _treeFolder;
    private readonly string _fragmentName;
    private readonly string _fragmentPath;

    public MeaningFactReader(string treeFolder)
    {
        _treeFolder = treeFolder;
    }

    private MeaningFactReader(string fragmentName, string fragmentPath)
    {
        _treeFolder = string.Empty;
        _fragmentName = fragmentName;
        _fragmentPath = fragmentPath;
    }

    /// <summary>
    /// A reader for the facts of one fragment of code, which name the file the fragment was given as <paramref name="fragmentName" />:
    /// it reads them as the facts of the file at <paramref name="fragmentPath" />.
    /// </summary>
    public static MeaningFactReader ForFragment(string fragmentName, string fragmentPath)
    {
        return new MeaningFactReader(fragmentName, fragmentPath);
    }

    /// <summary>
    /// The facts of one project and framework.
    /// </summary>
    /// <remarks>
    /// Throws <see cref="MeaningLogException" /> when the log is not complete evidence;
    /// <paramref name="expectedFiles" /> is how many source files the build said the project compiles, and fewer files
    /// analyzed than that is a log that was cut short.
    /// </remarks>
    public UnitFacts Read(IReadOnlyList<string> factLines, IReadOnlyList<string> closingLines, string partKey, int expectedFiles)
    {
        var closing = ReadClosing(closingLines);

        CheckClosing(closing, factLines, expectedFiles);

        return ReadFacts(factLines, closingLines[0], partKey, closing[2]);
    }

    /// <summary>
    /// The facts of one fragment of code, which were read with no build and so have no closing entry to check them against.
    /// </summary>
    /// <remarks>
    /// Only for a reader made by <see cref="ForFragment" />. A fact of a build's log is never read this way.
    /// </remarks>
    public UnitFacts ReadFragment(IReadOnlyList<string> factLines, string partKey, string assembly)
    {
        if(_fragmentName == null)
            throw new InvalidOperationException("only a reader made for a fragment reads facts that have no closing entry");

        return ReadFacts(factLines, string.Empty, partKey, assembly);
    }

    private UnitFacts ReadFacts(IReadOnlyList<string> factLines, string closingLine, string partKey, string assembly)
    {
        var batch = new FactBatch(assembly);
        var foreign = 0;

        foreach(var line in factLines)
        {
            if(!ReadFact(FactLine.Split(line), batch))
                foreign++;
        }

        // a log none of whose facts names a file of the tree was written about another place, and cannot be relied on
        if(foreign > 0 && foreign == factLines.Count)
            throw new MeaningLogException($"the meaning analyzer named no file inside the private copy ({_treeFolder}), so what it says cannot be placed in the repository");

        return new UnitFacts
        {
            PartKey = partKey,
            FactLines = factLines,
            ClosingLine = closingLine,
            Declarations = batch.Declarations,
            Uses = batch.Uses,
            Switches = batch.Switches,
            Constructs = batch.Constructs,
            ConstFields = batch.ConstFields()
        };
    }

    private static string[] ReadClosing(IReadOnlyList<string> closingLines)
    {
        if(closingLines.Count == 0)
            throw new MeaningLogException("the log has no closing entry of the meaning analyzer, so its facts may be missing or cut short (the repository may have switched analyzers off)");

        if(closingLines.Count > 1)
            throw new MeaningLogException("the log has more than one closing entry of the meaning analyzer");

        var fields = FactLine.Split(closingLines[0]);

        if(fields.Length != ClosingFields || string.CompareOrdinal(fields[0], ClosingLabel) != 0)
            throw new MeaningLogException("the closing entry of the meaning analyzer is not written as expected");

        if(string.CompareOrdinal(fields[1], FormatVersion) != 0)
            throw new MeaningLogException($"the meaning analyzer wrote format {fields[1]}, and this version of CommitFence reads format {FormatVersion}");

        return fields;
    }

    private static void CheckClosing(string[] closing, IReadOnlyList<string> factLines, int expectedFiles)
    {
        var count = FactLine.ReadNumber(closing[4], "the number of facts");

        if(count != factLines.Count)
            throw new MeaningLogException($"the closing entry of the meaning analyzer counts {count} facts and the log holds {factLines.Count}");

        if(string.CompareOrdinal(closing[5], Checksum(factLines)) != 0)
            throw new MeaningLogException("the checksum in the closing entry of the meaning analyzer is not that of the facts in the log");

        var analyzed = FactLine.ReadNumber(closing[3], "the number of files analyzed");

        if(analyzed < expectedFiles)
            throw new MeaningLogException($"the meaning analyzer looked at {analyzed} of the {expectedFiles} source files the project compiles");
    }

    private static string Checksum(IReadOnlyList<string> factLines)
    {
        var sorted = new List<string>(factLines);

        sorted.Sort(StringComparer.Ordinal);

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", sorted)));

        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>
    /// Takes one fact in, and says whether it was about a file of the tree. A fact about a file from outside it, such as
    /// a source file that a package adds to the compile, is not the repository's and is left out.
    /// </summary>
    private bool ReadFact(string[] fields, FactBatch batch)
    {
        var label = fields[0];

        if(string.CompareOrdinal(label, "S") == 0)
            return ReadSwitch(fields, batch.Switches);

        if(string.CompareOrdinal(label, "N") == 0 || string.CompareOrdinal(label, "T") == 0)
            return ReadConstruct(fields, batch.Constructs);

        if(string.CompareOrdinal(label, "K") == 0 || string.CompareOrdinal(label, "Q") == 0 || string.CompareOrdinal(label, "E") == 0)
            return ReadConstField(fields, batch);

        return ReadDeclarationOrUse(fields, batch);
    }

    private bool ReadDeclarationOrUse(string[] fields, FactBatch batch)
    {
        var isDeclaration = string.CompareOrdinal(fields[0], "D") == 0 && fields.Length == DeclarationFields;

        if(!isDeclaration && !(string.CompareOrdinal(fields[0], "U") == 0 && fields.Length == UseFields))
            throw new MeaningLogException("a fact of the meaning analyzer is not written as expected");

        var file = RelativeFile(fields[1]);

        if(file == null)
            return false;

        if(isDeclaration)
        {
            batch.Declarations.Add(ReadDeclaration(fields, file, batch.Assembly));
        }
        else
        {
            batch.Uses.Add(ReadUse(fields, file, batch.Assembly));
        }

        return true;
    }

    private bool ReadConstruct(string[] fields, List<ConstructFact> constructs)
    {
        if(fields.Length != ConstructFields || !IsKnownWord(fields))
            throw new MeaningLogException("a construct fact of the meaning analyzer is not written as expected");

        var isNull = string.CompareOrdinal(fields[0], "N") == 0;
        var file = RelativeFile(fields[1]);

        if(file == null)
            return false;

        var start = new SourcePoint(FactLine.ReadNumber(fields[2], "a line"), FactLine.ReadNumber(fields[3], "a column"));

        constructs.Add(new ConstructFact(file, start, isNull ? ConstructKinds.NullComparison : ConstructKinds.ThisAccess, fields[4]));
        return true;
    }

    private static bool IsKnownWord(string[] fields)
    {
        return string.CompareOrdinal(fields[0], "N") == 0 ? ConstructType.IsOperandKind(fields[4]) : ConstructType.IsMemberKind(fields[4]);
    }

    private bool ReadConstField(string[] fields, FactBatch batch)
    {
        var expected = string.CompareOrdinal(fields[0], "K") == 0 ? ConstDeclarationFields : string.CompareOrdinal(fields[0], "Q") == 0 ? NeededFields : ChainFields;

        if(fields.Length != expected)
            throw new MeaningLogException("a const field fact of the meaning analyzer is not written as expected");

        var file = RelativeFile(fields[1]);

        if(string.CompareOrdinal(fields[0], "Q") == 0)
            batch.AddNeeded(fields[2]);

        if(string.CompareOrdinal(fields[0], "E") == 0)
            batch.AddChain(fields[2], fields[3]);

        if(string.CompareOrdinal(fields[0], "K") == 0 && file != null)
        {
            var start = new SourcePoint(FactLine.ReadNumber(fields[2], "a line"), FactLine.ReadNumber(fields[3], "a column"));

            batch.AddConstDeclaration(new ConstDeclarationFact(file, start, SplitBy(fields[4], ';')));
        }

        return file != null;
    }

    private static MeaningDeclaration ReadDeclaration(string[] fields, string file, string assembly)
    {
        var start = new SourcePoint(FactLine.ReadNumber(fields[2], "a line"), FactLine.ReadNumber(fields[3], "a column"));

        return new MeaningDeclaration
        {
            File = file,
            Start = start,
            Kind = fields[4],
            Name = fields[5],
            Assembly = assembly,
            Access = fields[6],
            ContainerAccess = fields[7]
        };
    }

    private MeaningUse ReadUse(string[] fields, string file, string assembly)
    {
        var places = ReadPlaces(fields[9]);

        ReadWrittenNames(fields[10], places);
        ReadDetails(fields, places);

        var usedFile = RelativeFile(fields[8]);

        if(usedFile == null)
            usedFile = string.Empty;

        // what is used may be declared in a file from outside the tree: then it has no file of the repository
        return new MeaningUse
        {
            File = file,
            Member = fields[2],
            MemberNamespace = fields[3],
            MemberAssembly = assembly,
            Used = fields[4],
            UsedType = fields[5],
            UsedNamespace = fields[6],
            UsedAssembly = fields[7],
            UsedFile = usedFile,
            Places = places
        };
    }

    private bool ReadSwitch(string[] fields, List<SwitchFact> switches)
    {
        if(fields.Length != SwitchFields || !SwitchStatementType.IsGoverningKind(fields[4]))
            throw new MeaningLogException("a switch fact of the meaning analyzer is not written as expected");

        var file = RelativeFile(fields[1]);

        if(file == null)
            return false;

        var start = new SourcePoint(FactLine.ReadNumber(fields[2], "a line"), FactLine.ReadNumber(fields[3], "a column"));

        switches.Add(new SwitchFact(file, start, fields[4]));
        return true;
    }

    private static void ReadWrittenNames(string names, List<SourcePoint> places)
    {
        if(names.Length == 0)
            return;

        var index = 0;

        foreach(var range in names.AsSpan().Split(','))
        {
            if(index >= places.Count)
                throw new MeaningLogException("a use fact of the meaning analyzer has more written names than places");

            var name = names.AsSpan()[range];

            if(!name.IsEmpty)
                WrittenUseNames.Add(places[index], name.ToString());

            index++;
        }
    }

    /// <summary>
    /// The call marks, the type arguments and the parameter types of each place: lists in the order of the places that
    /// leave out their empty entries at the end.
    /// </summary>
    private static void ReadDetails(string[] fields, List<SourcePoint> places)
    {
        var calls = SplitBy(fields[11], ',');
        var typeArguments = SplitBy(fields[12], ';');
        var passed = SplitBy(fields[13], ';');

        if(calls.Length > places.Count || typeArguments.Length > places.Count || passed.Length > places.Count)
            throw new MeaningLogException("a use fact of the meaning analyzer has more details than places");

        for(var i = 0; i < places.Count; i++)
        {
            var isCall = i < calls.Length && string.CompareOrdinal(calls[i], "1") == 0;
            var arguments = i < typeArguments.Length ? typeArguments[i] : string.Empty;
            var parameters = i < passed.Length ? passed[i] : string.Empty;

            if(isCall)
                UseDetails.Add(places[i], new UseDetail(true, arguments, parameters));
        }
    }

    private static List<SourcePoint> ReadPlaces(string text)
    {
        var places = new List<SourcePoint>();

        foreach(var place in TextPieces.PiecesOf(text, ','))
        {
            places.Add(ReadPlace(place));
        }

        return places;
    }

    private static SourcePoint ReadPlace(ReadOnlySpan<char> text)
    {
        var colon = text.IndexOf(':');

        if(colon < 0 || text.Slice(colon + 1).IndexOf(':') >= 0)
            throw new MeaningLogException($"a place of a fact of the meaning analyzer is written '{text.ToString()}' and not as line:column");

        return new SourcePoint(FactLine.ReadNumber(text.Slice(0, colon), "a line"), FactLine.ReadNumber(text.Slice(colon + 1), "a column"));
    }

    private static string[] SplitBy(string text, char separator)
    {
        return TextPieces.PiecesOf(text, separator).ToArray();
    }

    /// <summary>
    /// The file's path from the top of the tree; nothing for a file that is not inside the tree.
    /// </summary>
    private string RelativeFile(string path)
    {
        if(path.Length == 0)
            return string.Empty;

        if(_fragmentName != null)
            return string.CompareOrdinal(path, _fragmentName) == 0 ? _fragmentPath : null;

        var relative = ToolchainPaths.RelativeTo(_treeFolder, path);

        return Path.IsPathRooted(relative) ? null : relative;
    }
}