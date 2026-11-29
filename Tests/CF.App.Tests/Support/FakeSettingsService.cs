using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
    private static readonly (string Word, int Count)[] _words =
        [("error", 41), ("warning", 6), ("suggestion", 20), ("silent, none", 11)];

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

    public void OutsideEdit()
    {
        _revision++;
    }

    public StrictnessReport Show(string folder)
    {
        var current = Custom ?? _current;
        var mappings = new List<Strictness> { Strictness.For(StrictnessPreset.Quiet), Strictness.Standard, Strictness.For(StrictnessPreset.Strict) };

        if(Custom != null)
            mappings.Add(Custom);

        var rows = _words.Select(word => new StrictnessRow(word.Word, mappings.Select(mapping => mapping.EffectOf(word.Word)).ToList())).ToList();
        var counts = _words.ToLookup(word => current.EffectOf(word.Word), word => word.Count);

        return new StrictnessReport
        {
            Current = current,
            Columns = PresetsOf(mappings),
            Rows = rows,
            Blocking = Total(counts[Severity.Block]),
            Warning = Total(counts[Severity.Warn]),
            Off = Total(counts[null])
        };
    }

    public Strictness SetStrictness(string folder, StrictnessPreset preset)
    {
        return ChangeStrictness(folder, _ => Strictness.For(preset)).After;
    }

    public StrictnessChange ChangeStrictness(string folder, Func<Strictness, Strictness> change, string expectedRevision = null)
    {
        SaveGate?.Wait();
        if(SaveFailure != null)
            throw SaveFailure;

        var previousRevision = _revision.ToString(CultureInfo.InvariantCulture);

        if(expectedRevision != null && previousRevision != expectedRevision)
            throw new RuleChangeException("Could not undo: commitfence.json changed on disk.");

        var before = Custom ?? _current;
        var after = change(before);

        Saved.Add(after.Preset);
        _current = after;
        Custom = after.Preset == StrictnessPreset.Custom ? after : null;
        return new StrictnessChange(before, after, previousRevision, (++_revision).ToString(CultureInfo.InvariantCulture));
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

    private static int Total(IEnumerable<int> counts)
    {
        var total = 0;

        foreach(var count in counts)
        {
            total += count;
        }

        return total;
    }
}