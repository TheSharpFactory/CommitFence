using System;
using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Services;

namespace CF.App.Tests.Support;

/// <summary>
/// The exemptions the screen is drawn with: twenty-eight lines that set eight rules aside, in seventeen files, two of them with no reason.
/// </summary>
internal static class ExemptionSamples
{
    private static string CopiedReason { get; } = "Copied from Sharp Factory's updater, kept as it is there";

    private static string InternalReason { get; } = "Internal so the updater tests can swap the feed";

    private static string Commit { get; } = "4f2a91c".PadRight(40, '0');

    private static readonly ExemptionLine[] _lines = new ExemptionLine[]
    {
        new ExemptionLine { File = "Dependencies/CF.Adapters/Updates/ReleaseUpdater.cs", Line = 208, Rule = "TEAM001", Reason = CopiedReason },
        new ExemptionLine { File = "Dependencies/CF.Adapters/Updates/ReleaseUpdater.cs", Line = 241, Rule = "TEAM001", Reason = CopiedReason },
        new ExemptionLine { File = "Dependencies/CF.Adapters/Updates/ReleaseUpdater.cs", Line = 263, Rule = "TEAM001", Reason = CopiedReason },
        new ExemptionLine { File = "Dependencies/CF.Adapters/Updates/ReleaseUpdater.cs", Line = 302, Rule = "TEAM001", Reason = CopiedReason },
        new ExemptionLine { File = "Dependencies/CF.Adapters/Updates/ReleaseUpdater.cs", Line = 87, Rule = "TEAM011", Reason = InternalReason },
        new ExemptionLine { File = "App/CF.App/Rules/RulesViewModel.FileRules.cs", Line = 31, Rule = "CA1822", Reason = "Kept for the plug-in contract" },
        new ExemptionLine { File = "App/CF.App/Rules/RulesViewModel.FileRules.cs", Line = 58, Rule = "CA1822", Reason = "Kept for the plug-in contract" },
        new ExemptionLine { File = "App/CF.App/Rules/RulesViewModel.FileRules.cs", Line = 94, Rule = "CA1822", Reason = "The binding reads it on an instance" },
        new ExemptionLine { File = "Dependencies/CF.Core/Review/ExemptionFilter.cs", Line = 14, Rule = "TEAM011", Reason = "A test double reaches it" },
        new ExemptionLine { File = "Dependencies/CF.Core/Review/ExemptionFilter.cs", Line = 40, Rule = "TEAM013", Reason = "Reads the text it is given, not a file" },
        new ExemptionLine { File = "App/CF.App/Review/SentencePieces.axaml.cs", Line = 22, Rule = "CA1822", Reason = "The view binds it" },
        new ExemptionLine { File = "App/CF.App/Review/SentencePieces.axaml.cs", Line = 31, Rule = "IDE0051", Reason = "Used by the template" },
        new ExemptionLine { File = "Tests/CF.App.Tests/Support/Doubles.cs", Line = 120, Rule = "CA1822", Reason = "A double keeps the shape of what it replaces" },
        new ExemptionLine { File = "Tests/CF.App.Tests/Support/Doubles.cs", Line = 133, Rule = "CA1051", Reason = "A test double is read directly" },
        new ExemptionLine { File = "Dependencies/CF.Core/Updates/ReleaseNotes.cs", Line = 18, Rule = "TEAM013", Reason = "Pure text, no file is touched" },
        new ExemptionLine { File = "Dependencies/CF.Core/Updates/ReleaseNotes.cs", Line = 77, Rule = "TEAM013", Reason = "Pure text, no file is touched" },
        new ExemptionLine { File = "App/CF.App/Settings/MarkedText.cs", Line = 63, Rule = "IDE0055", Reason = "Aligned to read as a table" },
        new ExemptionLine { File = "App/CF.App/Settings/MarkedText.cs", Line = 91, Rule = "IDE0051", Reason = "Used by the style" },
        new ExemptionLine { File = "Dependencies/CF.Core/Review/SettingsInTree.cs", Line = 52, Rule = "TEAM013", Reason = "Reads the text it is given" },
        new ExemptionLine { File = "App/CF.Cli/Commands/ReviewArguments.cs", Line = 110, Rule = "TEAM001", Reason = "One line reads better here" },
        new ExemptionLine { File = "Dependencies/CF.Adapters/Updates/UpdateInstaller.cs", Line = 55, Rule = "TEAM001", Reason = CopiedReason },
        new ExemptionLine { File = "App/CF.App/Review/ReviewViewModel.cs", Line = 412, Rule = "TEAM001", Reason = null },
        new ExemptionLine { File = "Dependencies/CF.Adapters/Git/GitRunner.cs", Line = 22, Rule = "TEAM011", Reason = null },
        new ExemptionLine { File = "App/CF.App/Shell/Program.cs", Line = 14, Rule = "CA1822", Reason = "The entry point is called by the runtime" },
        new ExemptionLine { File = "App/CF.Cli/Commands/UsageText.cs", Line = 9, Rule = "IDE0055", Reason = "Aligned to read as a list" },
        new ExemptionLine { File = "Dependencies/CF.Core/Services/StructureService.cs", Line = 71, Rule = "TEAM012", Reason = "The judgment is stamped with the time it ended" },
        new ExemptionLine { File = "App/CF.App/Updates/UpdatesViewModel.cs", Line = 120, Rule = "TEAM012", Reason = "A timer asks the system for the hour" },
        new ExemptionLine { File = "Dependencies/CF.Core/Code/ArtifactReach.cs", Line = 28, Rule = "CA1051", Reason = "A record of two fields" }
    };

    /// <summary>
    /// The scan the pictures of the screen are made from, on main, at the commit 4f2a91c.
    /// </summary>
    public static ExemptionScan Picture()
    {
        var entries = new List<ExemptionEntry>();

        foreach(var line in _lines)
        {
            entries.Add(Entry(line));
        }

        return ExemptionScan.Of("main", Commit, entries);
    }

    /// <summary>
    /// A scan of this many allow comments in this many files, each with a reason: more than the screen opens in full.
    /// </summary>
    public static ExemptionScan Many(int files, int perFile)
    {
        var entries = new List<ExemptionEntry>();

        for(var i = 0; i < files; i++)
        {
            var path = $"src/Area{i / 10}/File{i:000}.cs";

            for(var at = 1; at <= perFile; at++)
            {
                entries.Add(Entry(new ExemptionLine { File = path, Line = (at * 10) + 5, Rule = "TEAM001", Reason = $"Reason {at}" }));
            }
        }

        return ExemptionScan.Of("main", Commit, entries);
    }

    /// <summary>
    /// A scan that found nothing in the last commit.
    /// </summary>
    public static ExemptionScan None()
    {
        return ExemptionScan.Of("main", Commit, Array.Empty<ExemptionEntry>());
    }

    private static ExemptionEntry Entry(ExemptionLine line)
    {
        var form = FormOf(line);
        var finding = form == ExemptionForm.AllowComment && line.Reason == null;

        return new ExemptionEntry(line.File, line.Line)
        {
            RuleId = line.Rule,
            Form = form,
            Reason = line.Reason,
            IsFinding = finding,
            Lines = LinesAround(line, form)
        };
    }

    private static ExemptionForm FormOf(ExemptionLine line)
    {
        if(line.Rule.StartsWith("TEAM", StringComparison.Ordinal))
            return ExemptionForm.AllowComment;

        if(line.Line % 2 == 0)
            return ExemptionForm.Pragma;

        return ExemptionForm.SuppressMessage;
    }

    private static List<FileLine> LinesAround(ExemptionLine line, ExemptionForm form)
    {
        var directive = DirectiveText(line, form);
        var code = new string[] { "    {", "        var lockPath = Path.Combine(downloadFolder, \"update.lock\");", string.Empty, directive, "        if(File.Exists(lockPath))", "        {", "            return UpdateResult.Busy;" };
        var lines = new List<FileLine>();

        for(var i = 0; i < code.Length; i++)
        {
            lines.Add(new FileLine(line.Line - 3 + i, code[i]));
        }

        return lines;
    }

    private static string DirectiveText(ExemptionLine line, ExemptionForm form)
    {
        switch(form)
        {
            case ExemptionForm.Pragma:
                return $"        #pragma warning disable {line.Rule}" + (line.Reason == null ? string.Empty : " // " + line.Reason);
            case ExemptionForm.SuppressMessage:
                return $"        [SuppressMessage(\"Design\", \"{line.Rule}\", Justification = \"{line.Reason}\")]";
            case ExemptionForm.AllowComment:
                return $"        // commitfence:allow {line.Rule}" + (line.Reason == null ? string.Empty : ": " + line.Reason);
            default:
                return string.Empty;
        }
    }
}