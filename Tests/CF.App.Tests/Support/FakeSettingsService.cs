using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using CF.Core.Findings;
using CF.Core.Rules;
using CF.Core.Services;

namespace CF.App.Tests.Support;

/// <summary>
/// The settings service of the tests: it keeps the strictness in memory, counts the rules by effect the way the test sets them, and
/// refuses to save when the test gives it a reason.
/// </summary>
internal sealed class FakeSettingsService : ISettingsService
{
    private static readonly StrictnessWordCount[] _words = new StrictnessWordCount[]
    {
        new StrictnessWordCount { Word = "error", Count = 41 },
        new StrictnessWordCount { Word = "warning", Count = 6 },
        new StrictnessWordCount { Word = "suggestion", Count = 20 },
        new StrictnessWordCount { Word = "silent, none", Count = 11 }
    };

    private readonly List<string> _excludedFolders = new List<string>();
    private Strictness _current = Strictness.Standard;
    private int _revision;

    /// <summary>
    /// The mapping the file holds when it is not a preset: the three words and what each does.
    /// </summary>
    public Strictness Custom { get; set; }

    public Exception SaveFailure { get; set; }

    /// <summary>
    /// When set, a save waits for it to be opened before it writes: the test chooses again while a save is in flight.
    /// </summary>
    public ManualResetEventSlim SaveGate { get; set; }

    public List<StrictnessPreset> Saved { get; } = new List<StrictnessPreset>();

    /// <summary>
    /// Changes the revision of the settings file, as an edit made outside the app would.
    /// </summary>
    public void OutsideEdit()
    {
        _revision++;
    }

    public StrictnessReport Show(string folder)
    {
        var current = CurrentMapping();
        var mappings = new List<Strictness> { Strictness.For(StrictnessPreset.Quiet), Strictness.Standard, Strictness.For(StrictnessPreset.Strict) };

        if(Custom != null)
            mappings.Add(Custom);

        var rows = new List<StrictnessRow>();

        foreach(var word in _words)
        {
            var effects = new List<Severity?>();

            foreach(var mapping in mappings)
            {
                effects.Add(mapping.EffectOf(word.Word));
            }

            rows.Add(new StrictnessRow(word.Word, effects));
        }

        return new StrictnessReport
        {
            Current = current,
            Columns = PresetsOf(mappings),
            Rows = rows,
            Blocking = CountWithEffect(current, Severity.Block),
            Warning = CountWithEffect(current, Severity.Warn),
            Off = CountWithEffect(current, null)
        };
    }

    public Strictness SetStrictness(string folder, StrictnessPreset preset)
    {
        return ChangeStrictness(folder, new FixedStrictness(Strictness.For(preset)).Change).After;
    }

    public StrictnessChange ChangeStrictness(string folder, Func<Strictness, Strictness> change, string expectedRevision = null)
    {
        if(SaveGate != null)
            SaveGate.Wait();

        if(SaveFailure != null)
            throw SaveFailure;

        var previousRevision = _revision.ToString(CultureInfo.InvariantCulture);

        if(expectedRevision != null && previousRevision != expectedRevision)
            throw new RuleChangeException("Could not undo: commitfence.json changed on disk.");

        var before = CurrentMapping();
        var after = change(before);

        Saved.Add(after.Preset);
        _current = after;
        Custom = after.Preset == StrictnessPreset.Custom ? after : null;

        return new StrictnessChange(before, after, previousRevision, (++_revision).ToString(CultureInfo.InvariantCulture));
    }

    public IReadOnlyList<string> ExcludedFolders(string folder)
    {
        return Array.AsReadOnly(_excludedFolders.ToArray());
    }

    public bool ExcludeFolder(string folder, string pattern)
    {
        return ChangeExcludedFolders(pattern, true);
    }

    public bool IncludeFolder(string folder, string pattern)
    {
        return ChangeExcludedFolders(pattern, false);
    }

    private bool ChangeExcludedFolders(string pattern, bool exclude)
    {
        var normalized = NormalizedPattern(pattern);
        var index = IndexOfPattern(_excludedFolders, normalized);
        var saved = index >= 0;

        if(saved == exclude)
            return false;

        if(exclude)
        {
            _excludedFolders.Add(normalized);
        }
        else
        {
            _excludedFolders.RemoveAt(index);
        }

        return true;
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

    private static List<StrictnessPreset> PresetsOf(List<Strictness> mappings)
    {
        var presets = new List<StrictnessPreset>();

        foreach(var mapping in mappings)
        {
            presets.Add(mapping.Preset);
        }

        return presets;
    }

    private Strictness CurrentMapping()
    {
        return Custom == null ? _current : Custom;
    }

    private static int CountWithEffect(Strictness mapping, Severity? effect)
    {
        var total = 0;

        foreach(var word in _words)
        {
            if(mapping.EffectOf(word.Word) == effect)
                total += word.Count;
        }

        return total;
    }
}