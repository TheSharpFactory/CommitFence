using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;

namespace CF.Core.Services;

/// <inheritdoc cref="ISettingsService" />
public sealed class SettingsService : ISettingsService
{
    private static readonly IReadOnlyList<string> _words = new string[] { "error", "warning", "suggestion", "silent, none" };

    private readonly ISettingsLock _settingsLock;
    private readonly SettingsFile _file;
    private readonly SettingsSaver _saver;
    private readonly FileRules _fileRules;

    /// <summary>Creates a settings service for the installed languages.</summary>
    /// <param name="fileSystem">The file system used to read and save settings.</param>
    /// <param name="settingsLock">The lock that serializes settings changes.</param>
    /// <param name="languages">The languages whose rules are listed.</param>
    public SettingsService(IFileSystem fileSystem, ISettingsLock settingsLock, IReadOnlyList<ILanguage> languages)
    {
        _settingsLock = settingsLock;
        var reader = new SettingsReader(languages);

        _file = new SettingsFile(fileSystem, reader);
        _saver = new SettingsSaver(fileSystem, reader);
        _fileRules = new FileRules(languages);
    }

    /// <inheritdoc />
    public StrictnessReport Show(string folder)
    {
        var path = SettingsFileName.PathIn(folder);
        var strictness = _file.Read(path).Strictness;
        var mappings = new List<Strictness>
        {
            Strictness.For(StrictnessPreset.Quiet), Strictness.Standard, Strictness.For(StrictnessPreset.Strict)
        };

        if(strictness.Preset == StrictnessPreset.Custom)
            mappings.Add(strictness);

        var places = ListedPlaces(path, strictness);
        var rows = Rows(mappings);

        return new StrictnessReport
        {
            Current = strictness,
            Columns = PresetsOf(mappings),
            Rows = rows,
            Blocking = CountWithSeverity(places, Severity.Block),
            Warning = CountWithSeverity(places, Severity.Warn),
            Off = CountOff(places)
        };
    }

    /// <inheritdoc />
    public Strictness SetStrictness(string folder, StrictnessPreset preset)
    {
        return ChangeStrictness(folder, null, null, preset).After;
    }

    /// <inheritdoc />
    public StrictnessChange ChangeStrictness(string folder, Func<Strictness, Strictness> change, string expectedRevision = null)
    {
        return ChangeStrictness(folder, change, expectedRevision, null);
    }

    private StrictnessChange ChangeStrictness(string folder, Func<Strictness, Strictness> change, string expectedRevision, StrictnessPreset? preset)
    {
        var path = SettingsFileName.PathIn(folder);

        using(var held = SettingsSaver.TakeLock(_settingsLock, path))
        {
            var version = _file.ReadVersion(path);
            var text = version.Text;
            var previousRevision = version.Revision;

            if(expectedRevision != null && string.CompareOrdinal(expectedRevision, previousRevision) != 0)
                throw new RuleChangeException("Could not undo: commitfence.json changed on disk.");

            var settings = _file.ParseAt(path, text);
            var before = settings.Strictness;
            var after = preset.HasValue ? Strictness.For(preset.Value) : change(before);

            if(after == settings.ConfiguredStrictness)
                return new StrictnessChange(before, after, previousRevision, previousRevision);

            var saved = _saver.SaveStrictness(path, text, settings.WithStrictness(after), previousRevision);
            // The file system port writes UTF-8 without a byte order mark.
            var revision = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(saved)));

            return new StrictnessChange(before, after, previousRevision, revision);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<string> ExcludedFolders(string folder)
    {
        return _file.Read(SettingsFileName.PathIn(folder)).ExcludeFolders;
    }

    /// <inheritdoc />
    public bool ExcludeFolder(string folder, string pattern)
    {
        return ChangeExcludedFolders(folder, pattern, true);
    }

    /// <inheritdoc />
    public bool IncludeFolder(string folder, string pattern)
    {
        return ChangeExcludedFolders(folder, pattern, false);
    }

    private bool ChangeExcludedFolders(string folder, string pattern, bool exclude)
    {
        var normalized = NormalizedPattern(pattern);
        var path = SettingsFileName.PathIn(folder);

        using(var held = SettingsSaver.TakeLock(_settingsLock, path))
        {
            var text = _file.ReadText(path);
            var settings = _file.ParseAt(path, text);
            var folders = new List<string>(settings.ExcludeFolders);
            var index = IndexOfPattern(folders, normalized);
            var saved = index >= 0;

            if(saved == exclude)
                return false;

            if(exclude)
            {
                folders.Add(normalized);
            }
            else
            {
                folders.RemoveAt(index);
            }

            _saver.Save(path, text, settings.WithExcludeFolders(folders));
            return true;
        }
    }

    private static string NormalizedPattern(string pattern)
    {
        try
        {
            return RuleSettings.NormalizeExcludedFolder(pattern);
        }
        catch(ArgumentException exception)
        {
            throw new RuleChangeException(exception.Message);
        }
    }

    private static int IndexOfPattern(List<string> folders, string pattern)
    {
        for(var i = 0; i < folders.Count; i++)
        {
            if(string.CompareOrdinal(folders[i], pattern) == 0)
                return i;
        }

        return -1;
    }

    private List<FileRulePlace> ListedPlaces(string path, Strictness strictness)
    {
        var places = new List<FileRulePlace>();

        foreach(var listing in _fileRules.List(path, strictness))
        {
            foreach(var rule in listing.Rules)
            {
                var place = rule.ListedPlace;

                if(place != null)
                    places.Add(place);
            }
        }

        return places;
    }

    private static List<StrictnessRow> Rows(List<Strictness> mappings)
    {
        var rows = new List<StrictnessRow>();

        foreach(var word in _words)
        {
            var effects = new List<Severity?>();

            foreach(var mapping in mappings)
            {
                effects.Add(mapping.EffectOf(word));
            }

            rows.Add(new StrictnessRow(word, effects));
        }

        return rows;
    }

    private static List<StrictnessPreset> PresetsOf(List<Strictness> mappings)
    {
        var presets = new List<StrictnessPreset>();

        foreach(var mapping in mappings)
        {
            presets.Add(mapping.Preset);
        }

        return presets;
    }

    private static int CountWithSeverity(List<FileRulePlace> places, Severity severity)
    {
        var count = 0;

        foreach(var place in places)
        {
            if(place.Severity == severity)
                count++;
        }

        return count;
    }

    private static int CountOff(List<FileRulePlace> places)
    {
        var count = 0;

        foreach(var place in places)
        {
            if(place.State == FileRuleState.Off)
                count++;
        }

        return count;
    }
}