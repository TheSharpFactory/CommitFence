using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Languages.CSharp.Toolchain;

namespace CF.Languages.CSharp.Meaning;

/// <summary>
/// The answers kept for trees already built, in the product's data folder, one file for each key (see
/// <see cref="MeaningKey" />).
/// </summary>
/// <remarks>
/// The tree before a push has normally been reviewed already as the tree after an earlier push, so one build is enough.
/// A kept file is read like a log: its facts must match their closing entry, or they are not used.
/// </remarks>
internal sealed class KeptAnswers
{
    private readonly IFileSystem _fileSystem;
    private readonly string _folder;

    public KeptAnswers(IFileSystem fileSystem, IDataFolder dataFolder)
    {
        _fileSystem = fileSystem;
        _folder = ToolchainPaths.Combine(Path.Combine(dataFolder.RootFolder, "csharp"), "answers");
    }

    /// <summary>
    /// The kept facts of every part asked for, or nothing when the key has no file, the file cannot be trusted, or some
    /// part is not in it.
    /// </summary>
    public IReadOnlyList<UnitFacts> Find(string key, IReadOnlyList<string> parts)
    {
        var file = ReadFile(key);

        if(file == null || file.Parts == null || file.TreeFolder == null)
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
        var existing = ReadFile(key);
        var updatedKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach(var unit in units)
        {
            updatedKeys.Add(unit.PartKey);
        }

        var parts = new List<KeptPartDto>();

        if(existing != null && string.CompareOrdinal(existing.TreeFolder, treeFolder) == 0 && existing.Parts != null)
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

        _fileSystem.CreateFolder(_folder);
        new OneStepFile(_fileSystem).Put(PathOf(key), JsonSerializer.Serialize(new KeptFileDto { TreeFolder = treeFolder, Parts = parts }, KeptJsonContext.Default.KeptFileDto));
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
        var gone = ToolchainPaths.Normalize(treeFolder);

        foreach(var path in FindKeptFiles())
        {
            var file = ReadPath(path);
            var isOfTheFolder = file != null && file.TreeFolder != null && string.Equals(ToolchainPaths.Normalize(file.TreeFolder), gone, ToolchainPaths.Comparison);

            if(isOfTheFolder)
                _fileSystem.DeleteFile(path);
        }
    }

    private IReadOnlyList<string> FindKeptFiles()
    {
        try
        {
            return _fileSystem.FindFiles(_folder, ".json", new List<string>());
        }
        catch(DirectoryNotFoundException)
        {
            return new List<string>();
        }
    }

    private KeptFileDto ReadFile(string key)
    {
        return ReadPath(PathOf(key));
    }

    private KeptFileDto ReadPath(string path)
    {
        if(!_fileSystem.FileExists(path))
            return null;

        try
        {
            return JsonSerializer.Deserialize(_fileSystem.ReadAllText(path), KeptJsonContext.Default.KeptFileDto);
        }
        catch(Exception exception) when(exception is JsonException || exception is IOException)
        {
            return null;
        }
    }

    private string PathOf(string key)
    {
        return ToolchainPaths.Combine(_folder, key + ".json");
    }
}