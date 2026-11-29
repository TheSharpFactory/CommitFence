using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Core.Ports;

namespace CF.Core.Services;

/// <summary>The structure settings and the last completed judgment of layer directions.</summary>
public sealed record StructureReport
{
    /// <summary>Creates a structure report.</summary>
    /// <param name="modules">The modules described by the current settings.</param>
    /// <param name="directions">The explicitly configured direction lists.</param>
    /// <param name="allowedDirections">The effective allowed directions.</param>
    /// <param name="lastJudgment">The last completed judgment, or null when none exists.</param>
    public StructureReport(IReadOnlyList<StructureModuleReport> modules, StructureDirectionLists directions, IReadOnlyList<StructureDirection> allowedDirections, StructureJudgment lastJudgment)
    {
        Modules = modules;
        Directions = directions;
        AllowedDirections = allowedDirections;
        LastJudgment = lastJudgment;
    }

    /// <summary>The modules described by the current settings.</summary>
    public IReadOnlyList<StructureModuleReport> Modules { get; init; }

    /// <summary>The explicitly configured direction lists.</summary>
    public StructureDirectionLists Directions { get; init; }

    /// <summary>The effective allowed directions.</summary>
    public IReadOnlyList<StructureDirection> AllowedDirections { get; init; }

    /// <summary>The last completed judgment, or null when none exists.</summary>
    public StructureJudgment LastJudgment { get; init; }

    /// <summary>The number of modules and allowed directions.</summary>
    public string CountSentence
    {
        get
        {
            var modules = $"{Modules.Count} {(Modules.Count == 1 ? "module" : "modules")}";

            return HasNoDirectionLists() ? modules + ", no directions set: every use is allowed" :
                $"{modules}, {AllowedDirections.Count} allowed {(AllowedDirections.Count == 1 ? "direction" : "directions")}";
        }
    }

    /// <summary>Uses from the last judgment whose direction is still forbidden between current modules.</summary>
    public IReadOnlyList<StructureBreach> ActiveBreaches
    {
        get
        {
            if(LastJudgment == null || HasNoDirectionLists())
                return Array.Empty<StructureBreach>();

            var modules = new HashSet<string>(StringComparer.Ordinal);

            foreach(var module in Modules)
            {
                modules.Add(module.Name);
            }

            var allowed = new HashSet<StructureDirection>(AllowedDirections);
            var active = new List<StructureBreach>();

            foreach(var breach in LastJudgment.Breaches)
            {
                if(IsActive(breach, modules, allowed))
                    active.Add(breach);
            }

            return active;
        }
    }

    /// <summary>The result of the last judgment under current directions, shared by the screen and the command.</summary>
    /// <param name="now">The current local time used to label the date.</param>
    /// <returns>A description of the outcome of the last judgment.</returns>
    public string JudgmentSentence(DateTimeOffset now)
    {
        if(LastJudgment == null)
            return "Not judged yet: no review has run";

        var count = ActiveBreaches.Count;

        switch(count)
        {
            case 0:
                return "Nothing breaks them in the last " + JudgmentScope(now);
            case 1:
                return "1 use breaks a direction";
            default:
                return $"{count} uses break a direction";
        }
    }

    /// <summary>The kind and time of the review that last judged the directions.</summary>
    /// <param name="now">The current local time used to label the date.</param>
    /// <returns>The scope and time of the last judgment, or an empty string if unavailable.</returns>
    public string JudgmentScope(DateTimeOffset now)
    {
        return LastJudgment == null ? string.Empty : $"review of {(LastJudgment.Folder == null ? "the changes" : LastJudgment.Folder)}, {TimeOf(LastJudgment.EndedAt, now)}";
    }

    private static bool IsActive(StructureBreach breach, HashSet<string> modules, HashSet<StructureDirection> allowed)
    {
        return string.CompareOrdinal(breach.FromModule, breach.ToModule) != 0
            && modules.Contains(breach.FromModule) && modules.Contains(breach.ToModule)
            && !allowed.Contains(new StructureDirection(breach.FromModule, breach.ToModule));
    }

    private bool HasNoDirectionLists()
    {
        return Directions != null && Directions.Allow == null && Directions.Forbid == null;
    }

    private static string TimeOf(DateTimeOffset ended, DateTimeOffset now)
    {
        var date = ended.Date == now.Date ? "today" : ended.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

        return date + " " + ended.ToString("HH:mm", CultureInfo.InvariantCulture);
    }
}