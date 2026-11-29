using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace CF.Languages.CSharp.Toolchain;

/// <summary>
/// Reads the log of a build that failed and says which rules, if any, were the only reason: the error results whose
/// identifier is not the compiler's own (those starting with CS).
/// </summary>
/// <remarks>
/// A log that holds a compiler error, or no rule error, or a rule whose identifier is not a plain one, or that cannot
/// be read, gives none, and the build stays failed as it is.
/// </remarks>
internal sealed class RuleErrorScanner
{
    private static string CompilerPrefix { get; } = "CS";

    private readonly SarifReader _sarifReader;

    public RuleErrorScanner(SarifReader sarifReader)
    {
        _sarifReader = sarifReader;
    }

    public IReadOnlyList<string> FindRuleErrorIds(string logPath)
    {
        var errors = ReadErrors(logPath);

        foreach(var error in errors)
        {
            if(IsCompilerError(error))
                return new List<string>();
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var ids = new List<string>();

        foreach(var error in errors)
        {
            var id = error.RuleId != null ? error.RuleId : string.Empty;

            if(seen.Add(id))
                ids.Add(id);
        }

        foreach(var id in ids)
        {
            if(!IsPlainIdentifier(id))
                return new List<string>();
        }

        return ids;
    }

    /// <summary>
    /// An identifier goes into the build's command line, so only one made of letters, digits and underscores is ever
    /// let through; with any other the build stays failed.
    /// </summary>
    private static bool IsPlainIdentifier(string id)
    {
        if(id.Length == 0)
            return false;

        foreach(var character in id)
        {
            if(!char.IsAsciiLetterOrDigit(character) && character != '_')
                return false;
        }

        return true;
    }

    private List<SarifResultDto> ReadErrors(string logPath)
    {
        try
        {
            var run = _sarifReader.Read(logPath);
            var errors = new List<SarifResultDto>();

            if(run.Results == null)
                return errors;

            foreach(var result in run.Results)
            {
                if(IsError(result))
                    errors.Add(result);
            }

            return errors;
        }
        catch(Exception exception) when(exception is JsonException || exception is IOException)
        {
            return new List<SarifResultDto>();
        }
    }

    private static bool IsError(SarifResultDto result)
    {
        var suppressed = result.Suppressions != null && result.Suppressions.Count > 0;

        return string.CompareOrdinal(result.Level, "error") == 0 && result.RuleId != null && !SarifMeaningNotes.IsMeaningRule(result.RuleId) && !suppressed;
    }

    private static bool IsCompilerError(SarifResultDto result)
    {
        return result.RuleId != null && result.RuleId.StartsWith(CompilerPrefix, StringComparison.Ordinal);
    }
}