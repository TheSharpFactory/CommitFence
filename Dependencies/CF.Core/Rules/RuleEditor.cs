using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Core.Code;

namespace CF.Core.Rules;

/// <summary>
/// Builds the rule a draft or a change describes.
/// </summary>
/// <remarks>
/// It does not judge it: the strict reader does that, on the text the rule would be written as, so that a change is
/// refused for exactly the reasons a file would be.
/// </remarks>
internal sealed class RuleEditor
{
    private readonly IReadOnlyList<ILanguage> _languages;

    public RuleEditor(IReadOnlyList<ILanguage> languages)
    {
        _languages = languages;
    }

    /// <summary>
    /// Refuses an id that a new rule may not have: letters, digits, '-', '_' and '.' only. A settings file that already
    /// holds another kind of id is still read as it is; only making a new id is limited.
    /// </summary>
    public static void CheckNewId(string id)
    {
        if(RuleId.NewRuleProblem(id, Array.Empty<RuleDefinition>()) != null)
            throw new RuleChangeException($"'{id}' is not a rule id. An id is letters, digits, '-', '_' and '.', with no space.");
    }

    public RuleDefinition Create(RuleDraft draft)
    {
        CheckNewId(draft.Id);
        var language = ChooseLanguage(draft.Language);
        var where = ToConditions(draft.Where, language, draft.ArtifactType, "require");
        var require = ToConditions(draft.Require, language, draft.ArtifactType, "where");

        return new RuleDefinition
        {
            Id = draft.Id,
            Language = language,
            ArtifactType = draft.ArtifactType,
            Severity = draft.Severity,
            Title = draft.Title,
            Where = where,
            Require = require,
            Forbid = draft.Forbid,
            Paths = draft.Paths,
            Message = NothingWhenEmpty(draft.Message),
            Why = NothingWhenEmpty(draft.Why),
            Enabled = draft.Enabled
        };
    }

    public RuleDefinition Change(RuleDefinition rule, RuleChange change)
    {
        var artifactType = change.ArtifactType == null ? rule.ArtifactType : change.ArtifactType;
        var where = change.Where == null ? rule.Where : ToConditions(change.Where, rule.Language, artifactType, "require");
        var require = change.Require == null ? rule.Require : ToConditions(change.Require, rule.Language, artifactType, "where");

        // A change that says forbid decides it; a change that gives requirements turns a forbidding rule into a requiring
        // one; otherwise the rule keeps what it had. A rule made to forbid, with no requirements given in the same change,
        // loses the requirements it had.
        var forbid = change.Forbid.HasValue ? change.Forbid.Value : change.Require == null && rule.Forbid;

        if(change.Forbid == true && change.Require == null)
            require = new List<RuleCondition>();

        return new RuleDefinition
        {
            Id = rule.Id,
            Language = rule.Language,
            ArtifactType = artifactType,
            Severity = rule.Severity,
            Title = change.Title == null ? rule.Title : change.Title,
            Where = where,
            Require = require,
            Forbid = forbid,
            Paths = change.Paths == null ? rule.Paths : change.Paths,
            Message = Replace(rule.Message, change.Message),
            Why = Replace(rule.Why, change.Why),
            Enabled = rule.Enabled
        };
    }

    private static string Replace(string current, string replacement)
    {
        return replacement == null ? current : NothingWhenEmpty(replacement);
    }

    private static string NothingWhenEmpty(string text)
    {
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private string ChooseLanguage(string languageId)
    {
        if(!string.IsNullOrWhiteSpace(languageId))
            return languageId;

        if(_languages.Count == 1)
            return _languages[0].Id;

        throw new RuleChangeException($"Say which language the rule is for. Languages: {RuleLanguages.Describe(_languages)}.");
    }

    private List<RuleCondition> ToConditions(IReadOnlyList<ConditionDraft> drafts, string languageId, string artifactTypeName, string otherClause)
    {
        var refusal = ClauseShape.Refusal(drafts, otherClause);

        if(refusal != null)
            throw new RuleChangeException(refusal);

        var artifactType = FindArtifactType(languageId, artifactTypeName);
        var conditions = new List<RuleCondition>();

        foreach(var draft in drafts)
        {
            conditions.Add(ToCondition(draft, artifactType));
        }

        return conditions;
    }

    private ArtifactType FindArtifactType(string languageId, string artifactTypeName)
    {
        var language = RuleLanguages.Find(_languages, languageId);

        return language == null ? null : language.Catalog.FindArtifactType(artifactTypeName);
    }

    private static RuleCondition ToCondition(ConditionDraft draft, ArtifactType artifactType)
    {
        var descriptor = artifactType == null ? null : artifactType.FindProperty(draft.PropertyName);
        var values = new List<PropertyValue>();

        foreach(var text in draft.Values)
        {
            values.Add(ToValue(text, descriptor));
        }

        return new RuleCondition(draft.PropertyName, draft.Comparison, values, draft.IsList);
    }

    /// <summary>
    /// A typed text becomes the kind of value its property holds. A text that does not fit stays text, and the strict
    /// reader then refuses it with the property's own message.
    /// </summary>
    private static PropertyValue ToValue(string text, PropertyDescriptor descriptor)
    {
        if(descriptor != null && descriptor.ValueType == PropertyValueType.Number && long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
            return PropertyValue.FromNumber(number);

        if(descriptor != null && descriptor.ValueType == PropertyValueType.Boolean && bool.TryParse(text, out var flag))
            return PropertyValue.FromBoolean(flag);

        return PropertyValue.FromText(text);
    }
}