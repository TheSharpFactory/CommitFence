using System;
using CF.Analysis.Fixing;
using CF.Core.Code;
using CF.Core.Findings;
using CF.Core.Rules;

namespace CF.Tests.Analysis.Fixing;

/// <summary>
/// Builds the rules, artifacts and places the tests of a fix use. Every word in them is made up for the test.
/// </summary>
internal static class FixSupport
{
    public static RuleCondition[] NoConditions { get; } = Array.Empty<RuleCondition>();

    public static PropertyValue Number(long number)
    {
        return PropertyValue.FromNumber(number);
    }

    public static PropertyValue Text(string text)
    {
        return PropertyValue.FromText(text);
    }

    public static PropertyValue Flag(bool flag)
    {
        return PropertyValue.FromBoolean(flag);
    }

    public static RuleCondition Condition(string property, Comparison comparison, params PropertyValue[] values)
    {
        return new RuleCondition(property, comparison, values);
    }

    public static RuleCondition[] Conditions(params RuleCondition[] conditions)
    {
        return conditions;
    }

    public static RuleDefinition Requiring(string artifactType, RuleCondition[] where, RuleCondition[] require)
    {
        return new RuleDefinition
        {
            Id = "TEST-REQUIRING",
            Language = "test",
            ArtifactType = artifactType,
            Severity = Severity.Block,
            Title = "A rule written for a test",
            Where = where,
            Require = require,
            Forbid = false,
            Paths = Array.Empty<string>(),
            Enabled = true
        };
    }

    public static RuleDefinition Forbidding(string artifactType, RuleCondition[] where)
    {
        return new RuleDefinition
        {
            Id = "TEST-FORBIDDING",
            Language = "test",
            ArtifactType = artifactType,
            Severity = Severity.Block,
            Title = "A rule written for a test",
            Where = where,
            Require = NoConditions,
            Forbid = true,
            Paths = Array.Empty<string>(),
            Enabled = true
        };
    }

    public static Property Prop(string name, PropertyValue value)
    {
        return new Property(name, PropertyKind.Syntax, value);
    }

    public static Artifact ArtifactOf(string type, params Property[] properties)
    {
        return new Artifact
        {
            Type = type,
            Language = "test",
            File = "test.txt",
            Span = new SourceSpan(3, 5, 3, 9),
            Properties = properties
        };
    }

    public static WriterCatalog CatalogOf(IPropertyWriter[] writers, IPlainForm[] plainForms)
    {
        return new WriterCatalog(writers, plainForms);
    }

    public static IPropertyWriter[] Writers(params IPropertyWriter[] writers)
    {
        return writers;
    }

    public static IPlainForm[] PlainForms(params IPlainForm[] plainForms)
    {
        return plainForms;
    }

    /// <summary>What the review does: finds what the artifact needs, then decides for its place.</summary>
    public static FixDecision Decide(RuleDefinition rule, Artifact artifact, WriterCatalog catalog)
    {
        var need = RuleTrial.FindNeed(rule, artifact);

        return FixDecider.Decide(rule, need, new Place(artifact, "text of the file", null), catalog);
    }
}