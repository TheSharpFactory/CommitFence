using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Fixes;
using CF.Core.Rules;

namespace CF.Core.Services;

/// <summary>What the preparation of one fix has found out so far: the rule, the file and the language that judges it.</summary>
internal sealed class FixWork
{
    public FixRequest Request { get; init; }

    public RuleDefinition Rule { get; set; }

    public IReadOnlyList<RuleDefinition> ApplicableRules { get; set; }

    public ILanguage Language { get; set; }

    public ICodeAnalysis Analysis { get; set; }

    public string Path { get; set; }

    public byte[] Bytes { get; set; }

    public FileEncoding Encoding { get; set; }
}