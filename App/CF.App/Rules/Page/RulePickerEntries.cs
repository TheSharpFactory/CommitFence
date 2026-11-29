using System.Collections.Generic;
using CF.Core.Code;
using CF.Core.Rules;

namespace CF.App.Rules.Page;

/// <summary>
/// The entries of the pickers in the head of a rule's sentence: the artifact types of the language, the languages, and require or
/// forbid.
/// </summary>
internal static class RulePickerEntries
{
    /// <summary>The key and the word of a rule that requires.</summary>
    public static string RequireKey { get; } = "require";

    /// <summary>The key and the word of a rule that forbids.</summary>
    public static string ForbidKey { get; } = "forbid";

    /// <summary>The artifact types of the language, the chosen one marked.</summary>
    public static List<PickerEntryViewModel> Artifacts(RuleCatalog catalog, string languageId, string artifactName)
    {
        var entries = new List<PickerEntryViewModel>();
        var language = catalog.FindLanguage(languageId);

        foreach(var type in ArtifactTypesOf(language))
        {
            entries.Add(new PickerEntryViewModel(new PickerEntryParts
            {
                Key = type.Name,
                Name = RuleCatalog.Words(type.Name),
                KindText = string.Empty,
                Group = string.Empty,
                IsCurrent = type.Name == artifactName,
                IsDisabled = false
            }));
        }

        return entries;
    }

    private static IReadOnlyList<ArtifactType> ArtifactTypesOf(LanguageCatalog language)
    {
        if(language == null || language.ArtifactTypes == null)
            return new List<ArtifactType>();

        return language.ArtifactTypes;
    }

    /// <summary>The languages, the chosen one marked; a saved rule cannot move to another.</summary>
    public static List<PickerEntryViewModel> Languages(RuleCatalog catalog, string languageId, bool isDraft)
    {
        var entries = new List<PickerEntryViewModel>();

        foreach(var language in catalog.Languages)
        {
            entries.Add(new PickerEntryViewModel(new PickerEntryParts
            {
                Key = language.Id,
                Name = language.Name,
                KindText = string.Empty,
                Group = string.Empty,
                IsCurrent = language.Id == languageId,
                IsDisabled = !isDraft && language.Id != languageId
            }));
        }

        return entries;
    }

    /// <summary>Require and forbid, the rule's own marked.</summary>
    public static List<PickerEntryViewModel> Kinds(bool isForbid)
    {
        return new List<PickerEntryViewModel>
        {
            new PickerEntryViewModel(new PickerEntryParts
            {
                Key = RequireKey,
                Name = RequireKey,
                KindText = "what follows must hold",
                Group = string.Empty,
                IsCurrent = !isForbid,
                IsDisabled = false
            }),
            new PickerEntryViewModel(new PickerEntryParts
            {
                Key = ForbidKey,
                Name = ForbidKey,
                KindText = "what follows must not hold",
                Group = string.Empty,
                IsCurrent = isForbid,
                IsDisabled = false
            })
        };
    }
}