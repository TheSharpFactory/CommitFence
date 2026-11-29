using System.Collections.Generic;
using CF.App.Rules.Page;
using CF.Core.Rules;

namespace CF.App.Review;

/// <summary>
/// One piece of a team rule's sentence as the open finding shows it: a plain word, the artifact the rule is for, or one
/// condition of the where clause or of the require clause.
/// </summary>
internal sealed class SentencePieceViewModel
{
    public SentencePieceKind Kind { get; private init; }

    /// <summary>
    /// The plain word that stands before the token or tokens of the piece: "For", "where", "and", "require", "forbid".
    /// </summary>
    public string Lead { get; private init; } = string.Empty;

    /// <summary>
    /// The artifact or the property.
    /// </summary>
    public string Text { get; private init; } = string.Empty;

    public string Comparison { get; private init; } = string.Empty;

    public string Value { get; private init; } = string.Empty;

    public bool IsWord
    {
        get
        {
            return Kind == SentencePieceKind.Word;
        }
    }

    public bool IsFor
    {
        get
        {
            return Kind == SentencePieceKind.For;
        }
    }

    public bool IsPath
    {
        get
        {
            return Kind == SentencePieceKind.Path;
        }
    }

    public bool IsWhere
    {
        get
        {
            return Kind == SentencePieceKind.Where;
        }
    }

    public bool IsRequire
    {
        get
        {
            return Kind == SentencePieceKind.Require;
        }
    }

    public bool IsCondition
    {
        get
        {
            return IsWhere || IsRequire;
        }
    }

    /// <summary>
    /// The piece as plain words, for a screen reader and for the tests.
    /// </summary>
    public string Spoken
    {
        get
        {
            var parts = new List<string>(4);

            foreach(var part in new string[] { Lead, Text, Comparison, Value })
            {
                if(part.Length > 0)
                    parts.Add(part);
            }

            return string.Join(" ", parts);
        }
    }

    /// <summary>
    /// The sentence of a rule in pieces that never break: "For" with the artifact; "where" or "and" with a condition's two joined
    /// tokens; "require" with its condition, or "forbid" alone. A row of pieces breaks between pieces only.
    /// </summary>
    public static IReadOnlyList<SentencePieceViewModel> Of(RuleDefinition rule)
    {
        var pieces = new List<SentencePieceViewModel>
        {
            new SentencePieceViewModel
            {
                Kind = SentencePieceKind.For,
                Lead = "For",
                Text = SentenceWords.Artifact(rule.ArtifactType)
            }
        };

        for(var i = 0; i < rule.Paths.Count; i++)
        {
            pieces.Add(new SentencePieceViewModel
            {
                Kind = SentencePieceKind.Path,
                Lead = i == 0 ? "within" : "or",
                Text = rule.Paths[i]
            });
        }

        AddClause(pieces, "where", rule.Where, SentencePieceKind.Where);
        if(rule.Forbid)
        {
            pieces.Add(new SentencePieceViewModel { Kind = SentencePieceKind.Word, Lead = "forbid" });
        }
        else
        {
            AddClause(pieces, "require", rule.Require, SentencePieceKind.Require);
        }

        return pieces;
    }

    /// <summary>
    /// The sample first rule, written as a finding writes a rule: the picture on the Rules screen when no rule is open.
    /// </summary>
    public static IReadOnlyList<SentencePieceViewModel> Specimen()
    {
        return new List<SentencePieceViewModel>
        {
            new SentencePieceViewModel { Kind = SentencePieceKind.For, Lead = "For", Text = "if statement" },
            new SentencePieceViewModel { Kind = SentencePieceKind.Where, Lead = "where", Text = "statements in body", Comparison = "is", Value = "1" },
            new SentencePieceViewModel { Kind = SentencePieceKind.Where, Lead = "and", Text = "body fits on one line", Comparison = "is", Value = "true" },
            new SentencePieceViewModel { Kind = SentencePieceKind.Require, Lead = "require", Text = "braces", Comparison = "is", Value = "false" }
        };
    }

    private static void AddClause(List<SentencePieceViewModel> pieces, string word, IReadOnlyList<RuleCondition> conditions, SentencePieceKind kind)
    {
        for(var i = 0; i < conditions.Count; i++)
        {
            var condition = conditions[i];
            var values = new List<string>();

            foreach(var value in condition.ExpectedValues)
            {
                values.Add(value.ToString());
            }

            pieces.Add(new SentencePieceViewModel
            {
                Kind = kind,
                Lead = i == 0 ? word : "and",
                Text = SentenceWords.Property(condition.PropertyName),
                Comparison = RuleSentence.ComparisonWords(condition.Comparison, condition.IsList),
                Value = SentenceWords.Value(values)
            });
        }
    }
}