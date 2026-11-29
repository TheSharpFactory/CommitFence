using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;

namespace CF.Core.Services;

/// <summary>Reads one committed file for a parallel repository scan.</summary>
internal sealed class ExemptionFileReader
{
    private static int LinesAround { get; } = 3;

    private readonly IGit _git;
    private readonly RepositoryLocation _repository;
    private readonly string _tree;
    private readonly bool _withLines;

    public ExemptionFileReader(IGit git, RepositoryLocation repository, string tree, bool withLines)
    {
        _git = git;
        _repository = repository;
        _tree = tree;
        _withLines = withLines;
    }

    public List<ExemptionEntry> Read(OwnedExemptionFile file)
    {
        var entries = new List<ExemptionEntry>();
        var text = _git.ReadFile(_repository, _tree, file.Path);

        if(text == null)
            return entries;

        var exemptions = (IReadOnlyList<SourceExemption>)null;

        try
        {
            exemptions = file.Language.ReadExemptions(new CodeFile(file.Path, file.Language.Id, text));
        }
        catch(CodeReadException)
        {
            return entries;
        }

        // Index source lines once per file, even when it has several exemptions.
        var starts = _withLines && exemptions.Count > 0 ? Excerpt.LineStarts(text) : null;

        foreach(var exemption in exemptions)
        {
            entries.Add(Entry(file.Path, text, starts, exemption));
        }

        return entries;
    }

    private static ExemptionEntry Entry(string path, string text, IReadOnlyList<int> starts, SourceExemption exemption)
    {
        var lines = new List<FileLine>();

        if(starts != null)
        {
            foreach(var line in Excerpt.Around(text, starts, exemption.Line, LinesAround))
            {
                lines.Add(new FileLine(line.Number, text.AsSpan(line.Start, line.End - line.Start).ToString()));
            }
        }

        return new ExemptionEntry(path, exemption.Line)
        {
            RuleId = exemption.Target,
            Form = exemption.Form,
            Reason = exemption.Reason,
            IsFinding = exemption.Form == ExemptionForm.AllowComment && exemption.Reason == null,
            Lines = lines
        };
    }
}