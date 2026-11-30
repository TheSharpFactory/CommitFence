using System;
using System.Collections.Generic;
using System.Linq;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;

namespace CF.Core.Services;

/// <summary>
/// Reads and writes the settings file through the file system port: answers questions about its rules, changes them,
/// and tries a rule on code.
/// </summary>
public sealed class RuleService : IRuleService
{
    private static string PastedCodeName { get; } = "(pasted code)";

    private readonly ISettingsLock _settingsLock;
    private readonly IReadOnlyList<ILanguage> _languages;
    private readonly SettingsFile _settingsFile;
    private readonly SettingsReader _settingsReader;
    private readonly SettingsSaver _settingsSaver;
    private readonly RuleEditor _ruleEditor;
    private readonly FileRules _fileRules;

    /// <summary>
    /// Creates the service for these languages.
    /// </summary>
    /// <param name="fileSystem">The file system used to read and save settings.</param>
    /// <param name="settingsLock">The lock that serializes settings changes.</param>
    /// <param name="languages">The languages that define the rule catalogs.</param>
    public RuleService(IFileSystem fileSystem, ISettingsLock settingsLock, IReadOnlyList<ILanguage> languages)
    {
        _settingsLock = settingsLock;
        _languages = languages;
        _settingsReader = new SettingsReader(languages);
        _settingsFile = new SettingsFile(fileSystem, _settingsReader);
        _settingsSaver = new SettingsSaver(fileSystem, _settingsReader);
        _ruleEditor = new RuleEditor(languages);
        _fileRules = new FileRules(languages);
    }

    /// <inheritdoc />
    public IReadOnlyList<RuleDefinition> ListRules(string settingsPath)
    {
        return LoadSettings(settingsPath).Rules;
    }

    /// <inheritdoc />
    public RuleDefinition ShowRule(string settingsPath, string ruleId)
    {
        return LoadSettings(settingsPath).FindRule(ruleId);
    }

    /// <inheritdoc />
    public IReadOnlyList<FileRuleListing> ListFileRules(string settingsPath)
    {
        return _fileRules.List(settingsPath, ReadOptionalStrictness(settingsPath));
    }

    /// <inheritdoc />
    public FileRule ShowFileRule(string settingsPath, string ruleId)
    {
        return _fileRules.Find(settingsPath, ruleId, ReadOptionalStrictness(settingsPath));
    }

    private Strictness ReadOptionalStrictness(string settingsPath)
    {
        var settings = _settingsFile.ReadIfPresent(settingsPath);

        return settings == null ? null : settings.Strictness;
    }

    /// <inheritdoc />
    public RuleSettings ReadSettings(string settingsPath)
    {
        return LoadSettings(settingsPath);
    }

    /// <inheritdoc />
    public string ReadRequires(string settingsPath)
    {
        return _settingsFile.ReadHighestRequires(settingsPath);
    }

    /// <inheritdoc />
    public RuleSettings ParseSettings(string text)
    {
        return _settingsFile.Parse(text);
    }

    /// <inheritdoc />
    public IReadOnlyList<LanguageCatalog> ListCatalogs(string languageId, string artifactTypeName)
    {
        var languages = new List<ILanguage>();

        foreach(var language in _languages)
        {
            if(languageId == null || string.CompareOrdinal(language.Id, languageId) == 0)
                languages.Add(language);
        }

        if(languages.Count == 0)
            throw new RuleChangeException($"'{languageId}' is not a language the product has. Known languages: {RuleLanguages.Describe(_languages)}.");

        var catalogs = new List<LanguageCatalog>();

        foreach(var language in languages)
        {
            catalogs.Add(CreateCatalog(language, artifactTypeName));
        }

        return catalogs;
    }

    /// <inheritdoc />
    public void SetEnabled(string settingsPath, string ruleId, bool enabled)
    {
        using(var held = SettingsSaver.TakeLock(_settingsLock, settingsPath))
        {
            SetEnabledLocked(settingsPath, ruleId, enabled);
        }
    }

    private void SetEnabledLocked(string settingsPath, string ruleId, bool enabled)
    {
        var text = ReadSettingsText(settingsPath);
        var settings = ParseAt(settingsPath, text);
        var rule = FindExistingRule(settingsPath, settings, ruleId);

        if(rule.SharedFrom == null)
        {
            Save(settingsPath, text, settings, ChangedEntries(settings, ruleId, rule.WithEnabled(enabled)));
        }
        else
        {
            Save(settingsPath, text, settings, SwitchedEntries(settings, rule, enabled));
        }
    }

    /// <summary>
    /// The entries with the switch of a shared rule set: an on/off entry that says what the shared file does not, or no
    /// entry at all when the rule is to stand as the shared file has it.
    /// </summary>
    private static List<RuleEntry> SwitchedEntries(RuleSettings settings, RuleDefinition rule, bool enabled)
    {
        var entries = CopyEntries(settings);
        var at = EntryIndex(entries, rule.Id);

        if(at >= 0)
            entries.RemoveAt(at);

        if(enabled == EnabledInSharedFile(settings, rule))
            return entries;

        entries.Insert(at >= 0 ? at : entries.Count, RuleEntry.ForSwitch(rule.Id, enabled));
        return entries;
    }

    private static bool EnabledInSharedFile(RuleSettings settings, RuleDefinition rule)
    {
        foreach(var file in settings.SharedFiles)
        {
            foreach(var shared in file.Rules)
            {
                if(string.CompareOrdinal(shared.Id, rule.Id) == 0)
                    return shared.Enabled;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public void SetSeverity(string settingsPath, string ruleId, Severity severity)
    {
        Change(settingsPath, ruleId, severity, null);
    }

    /// <inheritdoc />
    public void AddRule(string settingsPath, RuleDraft draft)
    {
        using(var held = SettingsSaver.TakeLock(_settingsLock, settingsPath))
        {
            AddRuleLocked(settingsPath, draft);
        }
    }

    private void AddRuleLocked(string settingsPath, RuleDraft draft)
    {
        var text = ReadSettingsText(settingsPath);
        var settings = ParseAt(settingsPath, text);

        CheckIdAvailable(draft.Id, settings);
        var added = _ruleEditor.Create(draft);
        var entries = CopyEntries(settings);

        entries.Add(RuleEntry.ForRule(added));

        Save(settingsPath, text, settings, entries);
    }

    /// <inheritdoc />
    public void AddRuleBefore(string settingsPath, RuleDraft draft, string beforeRuleId)
    {
        using(var held = SettingsSaver.TakeLock(_settingsLock, settingsPath))
        {
            AddNextTo(settingsPath, beforeRuleId, false, new AdjacentRule(draft));
        }
    }

    /// <inheritdoc />
    public void AddRuleAfter(string settingsPath, RuleDraft draft, string afterRuleId)
    {
        using(var held = SettingsSaver.TakeLock(_settingsLock, settingsPath))
        {
            AddNextTo(settingsPath, afterRuleId, true, new AdjacentRule(draft));
        }
    }

    /// <inheritdoc />
    public void CopyRule(string settingsPath, string ruleId, string newRuleId)
    {
        RuleEditor.CheckNewId(newRuleId);
        using(var held = SettingsSaver.TakeLock(_settingsLock, settingsPath))
        {
            AddNextTo(settingsPath, ruleId, true, new AdjacentRule(newRuleId));
        }
    }

    private static RuleDefinition CopyOf(RuleDefinition source, string newRuleId)
    {
        // a copy onto the id of its own shared source (ids compare without case, as everywhere) would put a rule of the repository in the place of the shared one
        if(source.SharedFrom != null && string.Equals(source.Id, newRuleId, StringComparison.OrdinalIgnoreCase))
            throw SharedRuleRefusal(source);

        return new RuleDefinition
        {
            Id = newRuleId,
            Language = source.Language,
            ArtifactType = source.ArtifactType,
            Severity = source.Severity,
            Title = $"Copy of {source.Title}",
            Where = source.Where,
            Require = source.Require,
            Forbid = source.Forbid,
            Paths = source.Paths,
            Message = source.Message,
            Why = source.Why,
            Enabled = source.Enabled
        };
    }

    private static void CheckIdAvailable(string id, RuleSettings settings)
    {
        var existing = RuleId.FindTaken(id, settings.Rules);

        if(existing != null)
            throw new RuleChangeException($"The rule id '{id}' is already used by “{existing.Title}”.");

        if(EntryIndex(settings.Entries, id) >= 0)
            throw new RuleChangeException($"The rule id '{id}' is already used by an on/off entry of commitfence.json.");
    }

    private static RuleChangeException SharedRuleRefusal(RuleDefinition rule)
    {
        return new RuleChangeException($"{rule.Id} comes from {rule.SharedFrom}; change it there, or copy it to a rule of your own.");
    }

    private static void RefuseSharedRule(RuleDefinition rule)
    {
        if(rule.SharedFrom != null)
            throw SharedRuleRefusal(rule);
    }

    private void AddNextTo(string settingsPath, string anchorId, bool after, AdjacentRule addition)
    {
        var text = ReadSettingsText(settingsPath);
        var settings = ParseAt(settingsPath, text);
        var anchor = FindExistingRule(settingsPath, settings, anchorId);
        var entries = CopyEntries(settings);
        var added = addition.IsCopy ? CopyOf(anchor, addition.NewId) : _ruleEditor.Create(addition.Draft);

        CheckIdAvailable(added.Id, settings);
        entries.Insert(PlaceNextTo(entries, anchor, after), RuleEntry.ForRule(added));

        Save(settingsPath, text, settings, entries);
    }

    /// <summary>
    /// Where in the repository's own entries a rule goes that is added next to the anchor. The rules of the repository
    /// always follow the shared ones, so a rule added after a shared rule goes first among them, and nothing can be
    /// added before one.
    /// </summary>
    private static int PlaceNextTo(List<RuleEntry> entries, RuleDefinition anchor, bool after)
    {
        if(anchor.SharedFrom == null)
            return EntryIndex(entries, anchor.Id) + (after ? 1 : 0);

        if(!after)
            throw new RuleChangeException($"{anchor.Id} comes from {anchor.SharedFrom}; the rules of this repository always follow the shared ones, so nothing can be placed before it.");

        return 0;
    }

    /// <inheritdoc />
    public void ChangeRule(string settingsPath, string ruleId, RuleChange change)
    {
        Change(settingsPath, ruleId, null, change);
    }

    /// <inheritdoc />
    public void RemoveRule(string settingsPath, string ruleId)
    {
        using(var held = SettingsSaver.TakeLock(_settingsLock, settingsPath))
        {
            RemoveRuleLocked(settingsPath, ruleId);
        }
    }

    private void RemoveRuleLocked(string settingsPath, string ruleId)
    {
        var text = ReadSettingsText(settingsPath);
        var settings = ParseAt(settingsPath, text);

        RefuseSharedRule(FindExistingRule(settingsPath, settings, ruleId));
        var entries = new List<RuleEntry>();

        foreach(var entry in settings.Entries)
        {
            if(string.CompareOrdinal(entry.Id, ruleId) != 0)
                entries.Add(entry);
        }

        Save(settingsPath, text, settings, entries);
    }

    /// <inheritdoc />
    public RuleTryResult TryChangedRule(RuleTrialRequest request)
    {
        var settingsPath = request.SettingsPath;
        var ruleId = request.RuleId;
        var sourceText = request.SourceText;
        var fileName = request.FileName;
        var change = request.Change;
        var text = ReadSettingsText(settingsPath);
        var settings = ParseAt(settingsPath, text);
        var rule = FindExistingRule(settingsPath, settings, ruleId);

        RefuseSharedRule(rule);
        var changed = _ruleEditor.Change(rule, change);

        var entries = ChangedEntries(settings, ruleId, changed);

        CheckWouldSave(settingsPath, text, settings, entries);

        return Try(changed, sourceText, fileName);
    }

    /// <inheritdoc />
    public RuleTryResult TryNewRule(string settingsPath, RuleDraft draft, string sourceText, string fileName)
    {
        var text = ReadSettingsText(settingsPath);
        var settings = ParseAt(settingsPath, text);

        CheckIdAvailable(draft.Id, settings);
        var created = _ruleEditor.Create(draft);
        var entries = CopyEntries(settings);

        entries.Add(RuleEntry.ForRule(created));
        CheckWouldSave(settingsPath, text, settings, entries);

        return Try(created, sourceText, fileName);
    }

    /// <inheritdoc />
    public RuleTryResult TryRule(string settingsPath, string ruleId, string sourceText, string fileName)
    {
        var rule = FindExistingRule(settingsPath, LoadSettings(settingsPath), ruleId);

        return Try(rule, sourceText, fileName);
    }

    private void CheckWouldSave(string settingsPath, string currentText, RuleSettings settings, IReadOnlyList<RuleEntry> entries)
    {
        _settingsSaver.CheckWouldSave(settingsPath, settings.WithEntries(entries), NewlineOf(currentText));
    }

    private RuleTryResult Try(RuleDefinition rule, string sourceText, string fileName)
    {
        var language = RuleLanguages.Find(_languages, rule.Language);

        if(language == null)
            throw new InvalidOperationException($"The product has no language '{rule.Language}'.");

        if(string.IsNullOrEmpty(fileName) && ReadsFileName(rule, language))
        {
            return new RuleTryResult
            {
                Status = TryStatus.NeedsFileName,
                Verdicts = Array.Empty<ArtifactVerdict>(),
                Reason = $"This rule reads the file's name, so it cannot be tried on pasted code. Try it on a file with commitfence rules try {rule.Id} <file>."
            };
        }

        var file = new CodeFile(fileName == null ? PastedNameFor(language) : fileName, language.Id, sourceText);
        var artifacts = (IReadOnlyList<Artifact>)null;

        try
        {
            artifacts = language.Reader.ReadPiece(file);
        }
        catch(CodeReadException exception)
        {
            return new RuleTryResult
            {
                Status = TryStatus.DoesNotParse,
                Verdicts = new List<ArtifactVerdict>(),
                Reason = exception.Message,
                Line = exception.Line,
                Column = exception.Column
            };
        }

        if(!MeaningNeeds.Has(rule, language))
            return Tried(rule, artifacts, fileName);

        var answer = MeaningTrial.Enrich(language, rule, file, artifacts);

        if(answer.Reason != null)
        {
            return new RuleTryResult
            {
                Status = TryStatus.NeedsBuild,
                Verdicts = new List<ArtifactVerdict>(),
                Reason = answer.Reason
            };
        }

        return Tried(rule, answer.Artifacts, fileName);
    }

    private static RuleTryResult Tried(RuleDefinition rule, IReadOnlyList<Artifact> artifacts, string fileName)
    {
        return new RuleTryResult
        {
            Status = TryStatus.Tried,
            Verdicts = RuleTrial.Judge(rule, artifacts, fileName),
            Reason = string.Empty
        };
    }

    /// <summary>
    /// The name of pasted code: it ends as the files of the language do, because a language that reads meaning from the
    /// text of a file knows its files by their ending.
    /// </summary>
    private static string PastedNameFor(ILanguage language)
    {
        if(language.FileEndings.Count == 0)
            return PastedCodeName;

        return PastedCodeName + language.FileEndings[0];
    }

    private static bool ReadsFileName(RuleDefinition rule, ILanguage language)
    {
        var artifactType = language.Catalog.FindArtifactType(rule.ArtifactType);

        if(artifactType == null)
            return false;

        foreach(var condition in rule.Where.Concat(rule.Require))
        {
            var property = artifactType.FindProperty(condition.PropertyName);

            if(property != null && property.ReadsFileName)
                return true;
        }

        return false;
    }

    private static LanguageCatalog CreateCatalog(ILanguage language, string artifactTypeName)
    {
        var types = new List<ArtifactType>();

        foreach(var type in language.Catalog.ArtifactTypes)
        {
            if(artifactTypeName == null || string.CompareOrdinal(type.Name, artifactTypeName) == 0)
                types.Add(type);
        }

        if(types.Count == 0)
        {
            var known = new List<string>();

            foreach(var type in language.Catalog.ArtifactTypes)
            {
                known.Add(type.Name);
            }

            throw new RuleChangeException($"'{artifactTypeName}' is not an artifact type of {language.Id}. Known types: {string.Join(", ", known)}.");
        }

        return new LanguageCatalog(language.Id, language.Name, types);
    }

    private void Change(string settingsPath, string ruleId, Severity? severity, RuleChange change)
    {
        using(var held = SettingsSaver.TakeLock(_settingsLock, settingsPath))
        {
            var text = ReadSettingsText(settingsPath);
            var settings = ParseAt(settingsPath, text);
            var rule = FindExistingRule(settingsPath, settings, ruleId);

            RefuseSharedRule(rule);

            var changed = severity.HasValue ? rule.WithSeverity(severity.Value) : _ruleEditor.Change(rule, change);

            Save(settingsPath, text, settings, ChangedEntries(settings, ruleId, changed));
        }
    }

    /// <summary>
    /// The repository's own entries with the whole rule of this id replaced by the changed rule.
    /// </summary>
    private static List<RuleEntry> ChangedEntries(RuleSettings settings, string ruleId, RuleDefinition changed)
    {
        var entries = new List<RuleEntry>();

        foreach(var entry in settings.Entries)
        {
            entries.Add(string.CompareOrdinal(entry.Id, ruleId) == 0 && !entry.IsSwitch ? RuleEntry.ForRule(changed) : entry);
        }

        return entries;
    }

    private RuleDefinition FindExistingRule(string settingsPath, RuleSettings settings, string ruleId)
    {
        var rule = settings.FindRule(ruleId);

        if(rule != null)
            return rule;

        var refusal = _fileRules.RefusalFor(settingsPath, ruleId);

        throw refusal == null ? new RuleChangeException($"The settings file has no rule '{ruleId}'.") : refusal;
    }

    private static int EntryIndex(IReadOnlyList<RuleEntry> entries, string id)
    {
        for(var i = 0; i < entries.Count; i++)
        {
            if(string.CompareOrdinal(entries[i].Id, id) == 0)
                return i;
        }

        return -1;
    }

    private static List<RuleEntry> CopyEntries(RuleSettings settings)
    {
        var entries = new List<RuleEntry>();

        entries.AddRange(settings.Entries);

        return entries;
    }

    private void Save(string settingsPath, string currentText, RuleSettings settings, IReadOnlyList<RuleEntry> entries)
    {
        _settingsSaver.Save(settingsPath, currentText, settings.WithEntries(entries));
    }

    private static string NewlineOf(string text)
    {
        return text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    }

    private string ReadSettingsText(string settingsPath)
    {
        return _settingsFile.ReadText(settingsPath);
    }

    private RuleSettings LoadSettings(string settingsPath)
    {
        return _settingsFile.Read(settingsPath);
    }

    private RuleSettings ParseAt(string settingsPath, string text)
    {
        return _settingsFile.ParseAt(settingsPath, text);
    }
}