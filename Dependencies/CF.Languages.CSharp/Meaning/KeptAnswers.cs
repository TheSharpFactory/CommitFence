using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The answers kept for trees already built, in the product's data folder: a folder for each private copy, and in it a
/// gzip-compressed file for each key (see <see cref="MeaningKey" />).
/// </summary>
/// <remarks>
/// The tree before a push has normally been reviewed already as the tree after an earlier push, so one build is enough.
/// A kept file is read like a log: its facts must match their closing entry, or they are not used.
/// The folder of a private copy is rolled after every save, so that the data folder does not grow without end: see
/// <see cref="KeptAnswersTrim" />.
/// </remarks>
internal sealed class KeptAnswers
{
    /// <summary>
    /// What the kept files of one private copy may add up to, the two newest apart: 100 MB. A tree of this product's own
    /// size is about 3.3 MB compressed, so about thirty trees are kept, far more than the push after this one will ask for.
    /// </summary>
    public static long BudgetPerCopy { get; } = 100L * 1024 * 1024;

    /// <summary>
    /// The ending of a kept file.
    /// </summary>
    public static string FileExtension { get; } = ".json.gz";

    private readonly IFileSystem _fileSystem;
    private readonly string _folder;
    private readonly KeptAnswersTrim _trim;

    public KeptAnswers(IFileSystem fileSystem, IDataFolder dataFolder)
        : this(fileSystem, dataFolder, BudgetPerCopy)
    {
    }

    internal KeptAnswers(IFileSystem fileSystem, IDataFolder dataFolder, long budgetPerCopy)
    {
        _fileSystem = fileSystem;
        _folder = ToolchainPaths.Combine(Path.Combine(dataFolder.RootFolder, "csharp"), "answers");
        _trim = new KeptAnswersTrim(fileSystem, _folder, budgetPerCopy);
    }

    /// <summary>
    /// The kept facts of every part asked for, or nothing when the key has no file in the folder of the private copy, the
    /// file cannot be read or was kept for another folder, or some part is not in it.
    /// </summary>
    public IReadOnlyList<UnitFacts> Find(string key, string treeFolder, IReadOnlyList<string> parts)
    {
        var file = ReadFile(key, treeFolder);

        if(file == null || file.Parts == null || file.TreeFolder == null || !IsSameFolder(file.TreeFolder, treeFolder))
            return null;

        var reader = new MeaningFactReader(file.TreeFolder);
        var found = new List<UnitFacts>();

        foreach(var part in parts)
        {
            var kept = FindPart(file.Parts, part);
            var facts = kept == null ? null : TryRead(reader, kept);

            if(facts == null)
                return null;

            found.Add(facts);
        }

        return found;
    }

    /// <summary>
    /// Keeps the facts under the key, next to the facts of other parts already kept under it.
    /// </summary>
    public void Save(string key, string treeFolder, IReadOnlyList<UnitFacts> units)
    {
        var existing = ReadFile(key, treeFolder);
        var updatedKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach(var unit in units)
        {
            updatedKeys.Add(unit.PartKey);
        }

        var parts = new List<KeptPartDto>();

        if(existing != null && existing.TreeFolder != null && IsSameFolder(existing.TreeFolder, treeFolder) && existing.Parts != null)
        {
            foreach(var existingPart in existing.Parts)
            {
                if(!updatedKeys.Contains(existingPart.Part))
                    parts.Add(existingPart);
            }
        }

        foreach(var unit in units)
        {
            parts.Add(ToDto(unit));
        }

        var copyFolder = CopyFolderOf(treeFolder);

        _fileSystem.CreateFolder(copyFolder);
        new OneStepFile(_fileSystem).Put(PathOf(key, copyFolder), Compress(new KeptFileDto { TreeFolder = treeFolder, Parts = parts }));
        _trim.Trim(copyFolder);
    }

    private static bool IsSameFolder(string kept, string asked)
    {
        return string.Equals(ToolchainPaths.Normalize(kept), ToolchainPaths.Normalize(asked), ToolchainPaths.Comparison);
    }

    private static byte[] Compress(KeptFileDto file)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(file, KeptJsonContext.Default.KeptFileDto);
        var packed = new MemoryStream();

        using(var gzip = new GZipStream(packed, CompressionLevel.Optimal, true))
        {
            gzip.Write(json);
        }

        return packed.ToArray();
    }

    private static KeptPartDto FindPart(List<KeptPartDto> parts, string partKey)
    {
        foreach(var candidate in parts)
        {
            if(string.CompareOrdinal(candidate.Part, partKey) == 0)
                return candidate;
        }

        return null;
    }

    private static KeptPartDto ToDto(UnitFacts unit)
    {
        var warnings = new List<KeptWarningDto>(unit.CompilerWarnings.Count);

        foreach(var warning in unit.CompilerWarnings)
        {
            warnings.Add(new KeptWarningDto
            {
                File = warning.File,
                StartLine = warning.Span.StartLine,
                StartColumn = warning.Span.StartColumn,
                EndLine = warning.Span.EndLine,
                EndColumn = warning.Span.EndColumn,
                Id = warning.Id,
                Message = warning.Message
            });
        }

        var factLines = new List<string>(unit.FactLines.Count);

        factLines.AddRange(unit.FactLines);
        return new KeptPartDto { Part = unit.PartKey, Facts = factLines, Closing = unit.ClosingLine, Warnings = warnings };
    }

    private static UnitFacts TryRead(MeaningFactReader reader, KeptPartDto kept)
    {
        if(kept.Part == null || kept.Facts == null || kept.Closing == null || kept.Warnings == null)
            return null;

        var warnings = ReadWarnings(kept.Warnings);

        if(warnings == null)
            return null;

        try
        {
            var facts = reader.Read(kept.Facts, new List<string> { kept.Closing }, kept.Part, 0);

            facts.CompilerWarnings = warnings;
            return facts;
        }
        catch(MeaningLogException)
        {
            return null;
        }
    }

    private static List<CompilerWarningFact> ReadWarnings(List<KeptWarningDto> dtos)
    {
        var warnings = new List<CompilerWarningFact>(dtos.Count);

        foreach(var dto in dtos)
        {
            if(dto.File == null || Path.IsPathRooted(dto.File) || dto.Id == null || dto.Message == null)
                return null;

            if(dto.StartLine < 1 || dto.StartColumn < 1 || dto.EndLine < dto.StartLine || dto.EndColumn < 1)
                return null;

            var span = new SourceSpan(dto.StartLine, dto.StartColumn, dto.EndLine, dto.EndColumn);

            warnings.Add(new CompilerWarningFact(dto.File, span, dto.Id, dto.Message));
        }

        return warnings;
    }

    /// <summary>
    /// Drops the kept facts of every tree that was built in this folder: the private copy that was there is gone.
    /// </summary>
    public void RemoveOf(string treeFolder)
    {
        _fileSystem.DeleteFolder(CopyFolderOf(treeFolder));
    }

    private KeptFileDto ReadFile(string key, string treeFolder)
    {
        var path = PathOf(key, CopyFolderOf(treeFolder));

        if(!_fileSystem.FileExists(path))
            return null;

        try
        {
            using(var stream = _fileSystem.OpenRead(path))
            {
                using(var gzip = new GZipStream(stream, CompressionMode.Decompress))
                {
                    return JsonSerializer.Deserialize(gzip, KeptJsonContext.Default.KeptFileDto);
                }
            }
        }
        catch(Exception exception) when(exception is JsonException || exception is InvalidDataException || exception is IOException || exception is UnauthorizedAccessException)
        {
            return null;
        }
    }

    private string CopyFolderOf(string treeFolder)
    {
        return ToolchainPaths.Combine(_folder, HashedName.OfTreeFolder(treeFolder));
    }

    private static string PathOf(string key, string copyFolder)
    {
        return ToolchainPaths.Combine(copyFolder, key + FileExtension);
    }
}