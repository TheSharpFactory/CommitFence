using System.Collections.Generic;
using CF.Core.Findings;
using CF.Core.Ports;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Setup;

namespace CF.Core.Review;

/// <summary>
/// Finds and loads the settings file for a review, and refuses the review when the program is older than the repository
/// asks for.
/// </summary>
public sealed class SettingsInTree
{
    private readonly IFileSystem _fileSystem;
    private readonly SettingsFile _settingsFile;
    private readonly string _programVersion;

    /// <summary>
    /// Creates the helper.
    /// </summary>
    /// <param name="fileSystem">The file system used to locate the settings file.</param>
    /// <param name="settingsFile">The reader for local and shared settings.</param>
    /// <param name="programVersion">The running program's version.</param>
    public SettingsInTree(IFileSystem fileSystem, SettingsFile settingsFile, string programVersion)
    {
        _fileSystem = fileSystem;
        _settingsFile = settingsFile;
        _programVersion = programVersion;
    }

    /// <summary>
    /// A program older than the repository's requires key judges nothing: the review is incomplete, with the
    /// instruction to update. The version asked for is the highest requires across the repository's file and the shared
    /// files it extends. Returns true when it refused. A shared file that is missing or cannot be read is named first, by a
    /// <see cref="SettingsException" />, whatever the other files ask for and whatever the review is about to read.
    /// </summary>
    internal bool RefusesOlderProgram(string settingsPath, ReviewRun run, string workFolder = null)
    {
        _settingsFile.CheckSharedFilesAvailable(settingsPath, workFolder);
        var refusal = VersionRequirement.Refusal(_settingsFile.ReadHighestRequires(settingsPath, workFolder), _programVersion);

        if(refusal == null)
            return false;

        run.AddCoverage(TreeUnderReview.DefaultSettingsFile, CoverageStatus.Failed, refusal);
        return true;
    }

    /// <summary>
    /// The settings in the file, which must exist, with the shared rule files it extends. A relative path to a shared file
    /// that leaves the folder of the file, or is not found there, is taken from the work folder when one is given.
    /// </summary>
    internal RuleSettings Read(string settingsPath, string workFolder = null)
    {
        return _settingsFile.Read(settingsPath, workFolder);
    }

    /// <summary>
    /// The settings in the file. When the file is not required and does not exist there are none.
    /// </summary>
    internal RuleSettings Load(string settingsPath, bool required, string workFolder = null)
    {
        if(!required && !_fileSystem.FileExists(settingsPath))
            return null;

        return Read(settingsPath, workFolder);
    }

    /// <summary>
    /// Tells the review which shared rule files its rules came from, and what the merge of shared and own rules noticed.
    /// </summary>
    internal static void NoteSharedRules(RuleSettings settings, ReviewRun run)
    {
        if(settings == null)
            return;

        if(settings.SharedFiles.Count > 0)
        {
            var paths = new List<string>(settings.SharedFiles.Count);

            foreach(var file in settings.SharedFiles)
            {
                paths.Add(file.FullPath);
            }

            run.AddSharedNote("Shared rules read from " + string.Join(", ", paths) + ".");
        }

        foreach(var note in settings.Notes)
        {
            run.AddSharedNote(note);
        }
    }
}