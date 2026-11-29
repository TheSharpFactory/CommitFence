using System;
using System.Collections.Generic;
using System.IO;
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
        var rules = ReadRules(run);
        var findings = new List<Finding>();

        if(run.Results == null)
            return findings;

        foreach(var result in run.Results)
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

    private static Dictionary<string, SarifRuleDto> ReadRules(SarifRunDto run)
    {
        var rules = new Dictionary<string, SarifRuleDto>(StringComparer.Ordinal);

        if(run.Tool == null || run.Tool.Driver == null || run.Tool.Driver.Rules == null)
            return rules;

        foreach(var rule in run.Tool.Driver.Rules)
        {
            if(rule.Id != null)
                rules.TryAdd(rule.Id, rule);
        }

        return rules;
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

        return result.RuleId != null
            && !SarifMeaningNotes.IsMeaningRule(result.RuleId)
            && (string.CompareOrdinal(result.Level, "error") == 0
                || string.CompareOrdinal(result.Level, "warning") == 0
                || string.CompareOrdinal(result.Level, "note") == 0);
    }

    private Finding ToFinding(SarifResultDto result, Dictionary<string, SarifRuleDto> rules, ProjectUnit unit)
    {
        var ruleId = result.RuleId != null ? result.RuleId : string.Empty;

        rules.TryGetValue(ruleId, out var rule);
        var isCompilerRule = IsCompilerRule(rule);
        var isCompileError = isCompilerRule && string.CompareOrdinal(result.Level, "error") == 0 && IsDefaultError(rule);
        var region = FirstRegion(result);
        var file = FindFile(result);
        var place = file != null && region != null && region.StartLine > 0;
        var severity = string.CompareOrdinal(result.Level, "error") == 0 ? Severity.Block : Severity.Warn;
        var configured = isCompileError || _fileSettings == null ? null : _fileSettings.Read(file, ruleId);
        var source = isCompilerRule && configured == null ? FindingSource.Compiler : FindingSource.EditorConfig;
        var reach = place && !isCompileError ? ArtifactReach.OfSpan(new SourceSpan(region.StartLine, region.StartColumn, Math.Max(region.EndLine, region.StartLine), region.EndColumn)) : null;
        var message = result.Message != null && result.Message.Text != null ? result.Message.Text : string.Empty;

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
            Message = message,
            Reach = reach,
            ProjectFile = ToolchainPaths.RelativeTo(_treeFolder, unit.Project.Path),
            BuildFramework = unit.Framework,
            FileSeverity = configured == null ? null : FileWord(result.Level)
        };
    }

    private static bool IsCompilerRule(SarifRuleDto rule)
    {
        return rule != null && rule.Properties != null && rule.Properties.Tags != null && rule.Properties.Tags.Contains("Compiler");
    }

    private static bool IsDefaultError(SarifRuleDto rule)
    {
        return rule != null && rule.DefaultConfiguration != null && string.CompareOrdinal(rule.DefaultConfiguration.Level, "error") == 0;
    }

    private static string FileWord(string level)
    {
        return string.CompareOrdinal(level, "note") == 0 ? "suggestion" : level;
    }

    private string FindFile(SarifResultDto result)
    {
        if(result.Locations == null || result.Locations.Count == 0)
            return null;

        var physical = result.Locations[0].PhysicalLocation;

        if(physical == null || physical.ArtifactLocation == null)
            return null;

        var uri = physical.ArtifactLocation.Uri;

        if(string.IsNullOrEmpty(uri) || !Uri.TryCreate(uri, UriKind.Absolute, out var parsed) || !parsed.IsFile)
            return null;

        return ToolchainPaths.RelativeTo(_treeFolder, parsed.LocalPath);
    }
}