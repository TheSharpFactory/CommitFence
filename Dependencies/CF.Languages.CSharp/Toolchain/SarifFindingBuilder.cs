using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Languages.CSharp.EditorConfig;
using CF.Languages.CSharp.Meaning;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Turns the results of one compiler log into findings.
/// </summary>
/// <remarks>
/// A compile error is a diagnostic of the compiler that is an error without any configuration: it blocks wherever it is
/// and is never filtered by lines. Every other diagnostic is a rule of the compiler or of the .editorconfig and carries
/// the lines it covers, so that only those the push changed are kept. A
/// suppressed diagnostic is not a finding.
/// </remarks>
internal sealed class SarifFindingBuilder
{
    private static string LanguageId { get; } = "csharp";

    private readonly string _treeFolder;
    private readonly EditorConfigSeverity _fileSettings;

    public SarifFindingBuilder(string treeFolder, IFileSystem files = null)
    {
        _treeFolder = treeFolder;
        _fileSettings = files == null ? null : new EditorConfigSeverity(treeFolder, files);
    }

    public IReadOnlyList<Finding> Build(SarifRunDto run, ProjectUnit unit)
    {
        var rules = (run.Tool?.Driver?.Rules ?? new List<SarifRuleDto>()).Where(rule => rule.Id != null).GroupBy(rule => rule.Id).ToDictionary(group => group.Key, group => group.First());
        var findings = new List<Finding>();

        foreach(var result in run.Results ?? new List<SarifResultDto>())
        {
            if(IsFinding(result))
                findings.Add(ToFinding(result, rules, unit));
        }

        return findings;
    }

    /// <summary>
    /// Reads the compiler warnings (CS* at warning level, unsuppressed, placed on a source file of the tree) from the
    /// log.
    /// </summary>
    public IReadOnlyList<CompilerWarningFact> ReadCompilerWarnings(SarifRunDto run)
    {
        var warnings = new List<CompilerWarningFact>();

        if(run.Results == null)
            return warnings;

        foreach(var result in run.Results)
        {
            var warning = ToCompilerWarning(result);

            if(warning != null)
                warnings.Add(warning);
        }

        return warnings;
    }

    private CompilerWarningFact ToCompilerWarning(SarifResultDto result)
    {
        if(result.Suppressions != null && result.Suppressions.Count > 0)
            return null;

        if(result.RuleId == null || !result.RuleId.StartsWith("CS", StringComparison.Ordinal))
            return null;

        if(string.CompareOrdinal(result.Level, "warning") != 0)
            return null;

        var file = FindFile(result);

        if(file == null || Path.IsPathRooted(file))
            return null;

        var region = FirstRegion(result);

        if(region == null || region.StartLine < 1)
            return null;

        var startLine = region.StartLine;
        var startColumn = Math.Max(region.StartColumn, 1);
        var endLine = Math.Max(region.EndLine, startLine);
        var endColumn = Math.Max(region.EndColumn, 1);
        var message = result.Message != null && result.Message.Text != null ? result.Message.Text : string.Empty;

        return new CompilerWarningFact(file, new SourceSpan(startLine, startColumn, endLine, endColumn), result.RuleId, message);
    }

    private static SarifRegionDto FirstRegion(SarifResultDto result)
    {
        if(result.Locations == null || result.Locations.Count == 0)
            return null;

        var physical = result.Locations[0].PhysicalLocation;

        return physical != null ? physical.Region : null;
    }

    private static bool IsFinding(SarifResultDto result)
    {
        if(result.Suppressions != null && result.Suppressions.Count > 0)
            return false;

        return result.RuleId != null && !SarifMeaningNotes.IsMeaningRule(result.RuleId) && (result.Level == "error" || result.Level == "warning" || result.Level == "note");
    }

    private Finding ToFinding(SarifResultDto result, Dictionary<string, SarifRuleDto> rules, ProjectUnit unit)
    {
        var ruleId = result.RuleId ?? string.Empty;

        rules.TryGetValue(ruleId, out var rule);
        var isCompilerRule = rule?.Properties?.Tags != null && rule.Properties.Tags.Contains("Compiler");
        var isCompileError = isCompilerRule && result.Level == "error" && rule?.DefaultConfiguration?.Level == "error";
        var region = result.Locations?.FirstOrDefault()?.PhysicalLocation?.Region;
        var file = FindFile(result);
        var place = file != null && region != null && region.StartLine > 0;
        var severity = result.Level == "error" ? Severity.Block : Severity.Warn;
        var configured = isCompileError ? null : _fileSettings?.Read(file, ruleId);
        var source = isCompilerRule && configured == null ? FindingSource.Compiler : FindingSource.EditorConfig;
        var reach = place && !isCompileError ? ArtifactReach.OfSpan(new SourceSpan(region.StartLine, region.StartColumn, Math.Max(region.EndLine, region.StartLine), region.EndColumn)) : null;

        return new Finding
        {
            RuleId = ruleId,
            Source = source,
            Severity = severity,
            Language = LanguageId,
            Project = unit.Project.DisplayName,
            TargetFramework = unit.Framework,
            File = file,
            Line = place ? region.StartLine : null,
            Column = place ? region.StartColumn : null,
            Message = result.Message?.Text ?? string.Empty,
            Reach = reach,
            ProjectFile = ToolchainPaths.RelativeTo(_treeFolder, unit.Project.Path),
            BuildFramework = unit.Framework,
            FileSeverity = configured == null ? null : FileWord(result.Level)
        };
    }

    private static string FileWord(string level)
    {
        return level == "note" ? "suggestion" : level;
    }

    private string FindFile(SarifResultDto result)
    {
        var uri = result.Locations?.FirstOrDefault()?.PhysicalLocation?.ArtifactLocation?.Uri;

        if(string.IsNullOrEmpty(uri) || !Uri.TryCreate(uri, UriKind.Absolute, out var parsed) || !parsed.IsFile)
            return null;

        return ToolchainPaths.RelativeTo(_treeFolder, parsed.LocalPath);
    }
}