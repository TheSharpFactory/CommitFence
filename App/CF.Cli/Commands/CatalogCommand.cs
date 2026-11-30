using System;
using System.Collections.Generic;
using System.IO;
using CF.Core.Code;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Services;

namespace CF.Cli.Commands;

/// <summary>
/// Prints the artifact types of the languages and their properties, with the kind of value each takes and whether it
/// is read from the file alone.
/// </summary>
internal sealed class CatalogCommand
{
    private readonly IRuleService _ruleService;
    private readonly TextWriter _output;
    private readonly string _languageId;
    private readonly string _artifactTypeName;

    public CatalogCommand(IRuleService ruleService, TextWriter output, string languageId, string artifactTypeName)
    {
        _ruleService = ruleService;
        _output = output;
        _languageId = languageId;
        _artifactTypeName = artifactTypeName;
    }

    public ExitCode Run()
    {
        foreach(var catalog in _ruleService.ListCatalogs(_languageId, _artifactTypeName))
        {
            _output.WriteLine($"{catalog.Id}  {catalog.Name}");
            foreach(var artifactType in catalog.ArtifactTypes)
            {
                PrintArtifactType(artifactType);
            }
        }

        return ExitCode.Passed;
    }

    private void PrintArtifactType(ArtifactType artifactType)
    {
        var note = artifactType.KnownOnlyFromMeaning ? " (not known from the file alone)" : string.Empty;

        _output.WriteLine($"  {artifactType.Name}{note}: {artifactType.Description}");
        var width = WidestName(artifactType);

        foreach(var property in artifactType.Properties)
        {
            var comparisons = ComparisonWordsOf(property);

            _output.WriteLine($"    {property.Name.PadRight(width)}  {FormatValueType(property),-13}  {FormatKind(property),-14}  {property.Description} Comparisons: {string.Join(", ", comparisons)}.");
        }
    }

    private static int WidestName(ArtifactType artifactType)
    {
        var widest = 0;

        foreach(var property in artifactType.Properties)
        {
            widest = Math.Max(widest, property.Name.Length);
        }

        return widest;
    }

    private static List<string> ComparisonWordsOf(PropertyDescriptor property)
    {
        var words = new List<string>();

        foreach(var comparison in RuleComparisons.For(property.ValueType))
        {
            words.Add(RuleSentence.ComparisonWords(comparison));
        }

        return words;
    }

    private static string FormatValueType(PropertyDescriptor property)
    {
        if(property.ValueType == PropertyValueType.Number)
            return "number";

        return property.ValueType == PropertyValueType.Boolean ? "true or false" : "text";
    }

    private static string FormatKind(PropertyDescriptor property)
    {
        return property.Kind == PropertyKind.Meaning ? "not known from the file alone" : "reads the file";
    }
}