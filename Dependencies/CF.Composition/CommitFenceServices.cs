using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Ports;
using CF.Core.Services;

namespace CF.Composition;

/// <summary>
/// The services the programs use, all typed by Core. The programs never see which class implements which. The composition
/// sets each part once, when it creates the set; a test sets only the parts it uses.
/// </summary>
public sealed class CommitFenceServices
{
    /// <summary>
    /// The name and the version of the product.
    /// </summary>
    public IProductInfoService ProductInfo { get; init; }

    /// <summary>
    /// The clock.
    /// </summary>
    public IClock Clock { get; init; }

    /// <summary>
    /// Every language the product can review.
    /// </summary>
    public IReadOnlyList<ILanguage> Languages { get; init; }

    /// <summary>
    /// The rules of a settings file.
    /// </summary>
    public IRuleService Rules { get; init; }

    /// <summary>
    /// Reviews code against the rules.
    /// </summary>
    public IReviewService Review { get; init; }

    /// <summary>
    /// Installs the program and sets a repository up.
    /// </summary>
    public ISetupService Setup { get; init; }

    /// <summary>
    /// Says where a folder's settings file is and which repository the folder is in.
    /// </summary>
    public IFolderService Folders { get; init; }

    /// <summary>
    /// Updates the program in place from the latest release.
    /// </summary>
    public IUpdater Updater { get; init; }

    /// <summary>
    /// When the program last asked for a newer release.
    /// </summary>
    public IUpdateCheckRecord UpdateChecks { get; init; }

    /// <summary>Checks whether this machine can review pushes from a repository.</summary>
    public IDoctorService Doctor { get; init; }

    /// <summary>Reads and changes the strictness of a repository's settings.</summary>
    public ISettingsService Settings { get; init; }

    /// <summary>Reads and changes the structure rules of a repository.</summary>
    public IStructureService Structure { get; init; }

    /// <summary>Tells the languages of this build and what a repository holds of each.</summary>
    public ILanguageService LanguageReports { get; init; }

    /// <summary>What the app keeps about itself on this machine.</summary>
    public IMachineSettings Machine { get; init; }

    /// <summary>Finds the lines of the last commit that set a rule aside.</summary>
    public IExemptionService Exemptions { get; init; }

    /// <summary>Statistics about the reviews of pushes from a repository.</summary>
    public IStatsService Stats { get; init; }

    /// <summary>Previews and applies fixes for findings.</summary>
    public IFixService Fixes { get; init; }

    /// <summary>Removes what repositories that no longer exist left in the data folder.</summary>
    public ICleanUpService CleanUp { get; init; }
}