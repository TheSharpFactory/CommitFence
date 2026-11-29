using System.Linq;
using CF.Core.Code;

namespace CF.Core.Rules;

/// <summary>
/// Tells the rules that run on syntax alone from the rules that need meaning: a rule needs
/// meaning when it is for an artifact that only meaning knows, or when any condition asks about a property whose value
/// comes from the compiler.
/// </summary>
internal static class MeaningNeeds
{
    public static bool Has(RuleDefinition rule, ILanguage language)
    {
        var artifactType = language.Catalog.FindArtifactType(rule.ArtifactType);

        if(artifactType == null)
            return false;

        if(artifactType.KnownOnlyFromMeaning)
            return true;

        foreach(var condition in rule.Where.Concat(rule.Require))
        {
            var property = artifactType.FindProperty(condition.PropertyName);

            if(property != null && property.Kind == PropertyKind.Meaning)
                return true;
        }

        return false;
    }
}