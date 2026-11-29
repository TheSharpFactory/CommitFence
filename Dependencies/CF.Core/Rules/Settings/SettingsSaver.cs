using System;
using System.IO;
using CF.Core.Ports;

namespace CF.Core.Rules.Settings;

/// <summary>
/// Writes changed settings into the settings file safely.
/// </summary>
/// <remarks>
/// The file must still match what the change was made from, or nothing is written. The new text must read back
/// through the strict reader, and with the same structure rules, before the file is touched; it is then written beside
/// the file and put in place in one step, so a crash leaves the old file or the new one, never half.
/// </remarks>
internal sealed class SettingsSaver
{
    private static string TemporarySuffix { get; } = ".new";

    private readonly IFileSystem _fileSystem;
    private readonly SettingsReader _reader;

    public SettingsSaver(IFileSystem fileSystem, SettingsReader reader)
    {
        _fileSystem = fileSystem;
        _reader = reader;
    }

    public static IDisposable TakeLock(ISettingsLock settingsLock, string settingsPath)
    {
        try
        {
            return settingsLock.Take(settingsPath);
        }
        catch(TimeoutException)
        {
            throw new RuleChangeException($"Another command is changing {settingsPath}. Run this one again.");
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            throw new RuleChangeException("The settings file could not be locked, and it is unchanged: " + exception.Message);
        }
    }

    /// <summary>
    /// Judges settings as a save would, before anything is written: the text they would be written as must read back the
    /// same. Throws the same <see cref="RuleChangeException" /> a save would.
    /// </summary>
    public void CheckWouldSave(string settingsPath, RuleSettings settings, string newline)
    {
        CheckReadsBack(settingsPath, new SettingsWriter(newline).Write(settings, _reader.HigherFeatureVersion(settings)), settings);
    }

    public void Save(string settingsPath, string textRead, RuleSettings settings)
    {
        SaveText(settingsPath, new SettingsVersion(textRead, null), WriterFor(textRead).Write(settings, _reader.HigherFeatureVersion(settings)), settings);
    }

    public string SaveStructure(string settingsPath, string textRead, RuleSettings settings)
    {
        var writer = WriterFor(textRead);
        var text = writer.ReplaceStructure(textRead, settings.Structure);
        var featureVersion = _reader.HigherFeatureVersion(settings);

        if(featureVersion != null)
            text = writer.SetRequires(text, featureVersion);

        SaveText(settingsPath, new SettingsVersion(textRead, null), text, settings);
        return text;
    }

    public string SaveStrictness(string settingsPath, string textRead, RuleSettings settings, string revisionRead)
    {
        if(_fileSystem.IsReadOnly(settingsPath))
            throw new RuleChangeException("Could not write commitfence.json: the file is read-only.");

        var writer = WriterFor(textRead);
        var text = writer.SetStrictness(textRead, settings.Strictness);
        var featureVersion = _reader.HigherFeatureVersion(settings);

        if(featureVersion != null)
            text = writer.SetRequires(text, featureVersion);

        SaveText(settingsPath, new SettingsVersion(textRead, revisionRead), text, settings);
        return text;
    }

    public void Restore(string settingsPath, string textRead, string original)
    {
        SaveText(settingsPath, new SettingsVersion(textRead, null), original, _reader.Read(original, LoaderFor(settingsPath)));
    }

    private static SettingsWriter WriterFor(string textRead)
    {
        return new SettingsWriter(textRead.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n");
    }

    private SharedFileLoader LoaderFor(string settingsPath)
    {
        return new SharedFileLoader(_fileSystem, _reader, settingsPath, null);
    }

    private void SaveText(string settingsPath, SettingsVersion expected, string text, RuleSettings settings)
    {
        CheckReadsBack(settingsPath, text, settings);

        var temporaryPath = $"{settingsPath}.{Guid.NewGuid():N}{TemporarySuffix}";
        var created = false;

        try
        {
            _fileSystem.WriteNewFile(temporaryPath, text);
            created = true;
            CheckReadsBack(settingsPath, _fileSystem.ReadAllText(temporaryPath), settings);
            CheckUnchanged(settingsPath, expected.Text, expected.Revision);
            _fileSystem.ReplaceFile(temporaryPath, settingsPath);
        }
        catch(Exception exception) when(exception is IOException || exception is UnauthorizedAccessException)
        {
            RemoveOwnTemporaryFile(temporaryPath, created);
            throw new RuleChangeException("The settings file could not be written, and it is unchanged: " + exception.Message);
        }
        catch(RuleChangeException)
        {
            RemoveOwnTemporaryFile(temporaryPath, created);
            throw;
        }
    }

    private void CheckUnchanged(string settingsPath, string textRead, string revisionRead)
    {
        // another command or a person saved the file after it was read: this edit was made on old text, so writing it
        // would lose theirs
        if(!_fileSystem.FileExists(settingsPath) || !Matches(settingsPath, textRead, revisionRead))
            throw new RuleChangeException($"{settingsPath} changed while this command was working. Nothing was written; run the command again.");
    }

    private bool Matches(string settingsPath, string textRead, string revisionRead)
    {
        if(revisionRead == null)
            return string.CompareOrdinal(_fileSystem.ReadAllText(settingsPath), textRead) == 0;

        using(var file = _fileSystem.OpenRead(settingsPath))
        {
            return string.CompareOrdinal(SettingsFile.RevisionOf(file), revisionRead) == 0;
        }
    }

    private void RemoveOwnTemporaryFile(string temporaryPath, bool created)
    {
        if(created)
            _fileSystem.DeleteFile(temporaryPath);
    }

    private void CheckReadsBack(string settingsPath, string text, RuleSettings expected)
    {
        RuleSettings readBack;

        try
        {
            readBack = _reader.Read(text, LoaderFor(settingsPath));
        }
        catch(SettingsException exception)
        {
            throw new RuleChangeException(exception.Message);
        }

        var sameStructure = string.CompareOrdinal(readBack.Structure.Describe(), expected.Structure.Describe()) == 0;

        if(!sameStructure || !readBack.HasSameRulesAs(expected) || readBack.ConfiguredStrictness != expected.ConfiguredStrictness)
            throw new RuleChangeException("The settings would not read back the same, so nothing was written.");
    }
}