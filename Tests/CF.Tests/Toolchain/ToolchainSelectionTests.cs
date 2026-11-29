using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CF.Adapters.Machine;
using CF.Core.Collections;
using CF.Core.Findings;
using CF.Core.Texts;
using CF.Languages.CSharp.Toolchain;
using CF.Tests.Review.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Toolchain;

/// <summary>
/// What the toolchain decides before and after the build: which units a change makes necessary, and what a compiler's log
/// says about severity, place and suppression.
/// </summary>
public sealed class ToolchainSelectionTests
{
    private static string AllUnits { get; } = "Library (net9.0);Consumer (net9.0);Consumer (net11.0);Tool (net11.0);Other (net11.0)";

    private static string DownstreamUnits { get; } = "Consumer (net9.0);Consumer (net11.0);Tool (net11.0)";

    private static readonly SelectionCase[] _cases = new SelectionCase[]
    {
        new SelectionCase
        {
            Name = "owned source: its owner and everything that depends on it",
            IsWholeReview = false,
            Changes = "M:Library/Greeter.cs",
            Reviewed = "Library (net9.0);" + DownstreamUnits,
            BuiltOnly = string.Empty,
            Concerns = string.Empty
        },
        new SelectionCase
        {
            Name = "deleted project: every remaining unit",
            IsWholeReview = false,
            Changes = "D:Library/Library.csproj",
            Reviewed = AllUnits,
            BuiltOnly = string.Empty,
            Concerns = string.Empty
        },
        new SelectionCase
        {
            Name = "deleted linked source outside every project: every unit",
            IsWholeReview = false,
            Changes = "D:Linked/Gone.cs",
            Reviewed = AllUnits,
            BuiltOnly = string.Empty,
            Concerns = string.Empty
        },
        new SelectionCase
        {
            Name = "text inside a project: its owner and its dependents",
            IsWholeReview = false,
            Changes = "M:Consumer/notes.txt",
            Reviewed = DownstreamUnits,
            BuiltOnly = "Library (net9.0)",
            Concerns = string.Empty
        },
        new SelectionCase
        {
            Name = "custom props outside the projects: every unit",
            IsWholeReview = false,
            Changes = "M:build/Custom.props",
            Reviewed = AllUnits,
            BuiltOnly = string.Empty,
            Concerns = string.Empty
        },
        new SelectionCase
        {
            Name = "Directory.Build.targets of a sibling folder: every unit",
            IsWholeReview = false,
            Changes = "M:Consumer/Directory.Build.targets",
            Reviewed = AllUnits,
            BuiltOnly = string.Empty,
            Concerns = string.Empty
        },
        new SelectionCase
        {
            Name = "resource renamed to outside: the project it left",
            IsWholeReview = false,
            Changes = "R:Consumer/Strings.resx->Assets/new.resx",
            Reviewed = DownstreamUnits,
            BuiltOnly = "Library (net9.0)",
            Concerns = "Assets/new.resx=False;Consumer/Strings.resx=True"
        },
        new SelectionCase
        {
            Name = "root README: nothing",
            IsWholeReview = false,
            Changes = "M:README.md",
            Reviewed = string.Empty,
            BuiltOnly = string.Empty,
            Concerns = "README.md=False"
        },
        new SelectionCase
        {
            Name = "whole review: a prerequisite is only built, what depends on the target and an unrelated unit are left out",
            IsWholeReview = true,
            Changes = "M:Consumer/Use.cs|M:build/Extra.props",
            Reviewed = "Consumer (net9.0);Consumer (net11.0)",
            BuiltOnly = "Library (net9.0)",
            Concerns = string.Empty
        },
        new SelectionCase
        {
            Name = "whole review: a source shared by two units reviews both owners",
            IsWholeReview = true,
            Changes = "M:Shared/Common.cs",
            Reviewed = "Library (net9.0);Other (net11.0)",
            BuiltOnly = string.Empty,
            Concerns = string.Empty
        }
    };

    private static readonly string[] _ruleIds = new string[] { "CS0103", "IDE0044", "CA1050", "IDE0051", "IDE0060" };
    private static readonly Severity[] _severities = new Severity[] { Severity.Block, Severity.Block, Severity.Warn, Severity.Warn, Severity.Warn };
    private static readonly string[] _fileSeverities = new string[] { null, "error", null, "suggestion", null };
    private static readonly int[] _lines = new int[] { 7, 3, 1, 5 };

    /// <summary>The names of the changed-input cases.</summary>
    public static TheoryData<string> Changes { get; } = NamedCases.Names(_cases);

    /// <summary>The plan distinguishes reviewed units, build prerequisites and paths that concern the toolchain.</summary>
    /// <param name="caseName">The case that describes the changed inputs and expected plan.</param>
    [Theory]
    [MemberData(nameof(Changes))]
    public void AffectedUnitsFollowChangedInputs(string caseName)
    {
        var testCase = NamedCases.Find(_cases, caseName);
        var graph = new SelectorGraph(Path.Combine(TestPaths.Temp, "cf-selector"));

        var plan = graph.Select(testCase.IsWholeReview, TextPieces.PiecesOf(testCase.Changes.AsSpan(), '|'));
        var reviewedLabels = new List<string>();
        var builtOnlyLabels = new List<string>();

        foreach(var unit in plan.Order)
        {
            var labels = plan.ReviewedKeys.Contains(unit.Key) ? reviewedLabels : builtOnlyLabels;

            labels.Add(unit.Label);
        }

        StableSort.Sort(reviewedLabels, string.CompareOrdinal);
        StableSort.Sort(builtOnlyLabels, string.CompareOrdinal);

        Assert.Equal(SortedLabels(testCase.Reviewed), reviewedLabels);
        Assert.Equal(SortedLabels(testCase.BuiltOnly), builtOnlyLabels);
        Assert.Empty(plan.NotCovered);

        foreach(var concern in SortedLabels(testCase.Concerns))
        {
            var parts = TextPieces.PiecesOf(concern.AsSpan(), '=');

            Assert.Equal(bool.Parse(parts[1]), ChangeSelector.IsConcern(ToolchainPaths.Combine(graph.Tree, parts[0]), graph.ProjectFolders));
        }
    }

    /// <summary>A SARIF log keeps the severity, order, location and origin of unsuppressed findings.</summary>
    [Fact]
    public void SarifPreservesSeverityLocationAndSuppression()
    {
        using(var folder = new TestFolder())
        {
            var graph = new SelectorGraph(folder.Path);

            TreeFiles.Write(graph.Tree, ".editorconfig", "[*.cs]\ndotnet_diagnostic.IDE0044.severity = warning\ndotnet_diagnostic.IDE0051.severity = suggestion\n");

            var unit = ConsumerUnit(graph.Graph.Units);
            var use = ToolchainPaths.Combine(graph.Tree, "Consumer/Use.cs");
            var text = new SarifLogText()
                .Rule("CS0103", "error", true)
                .Rule("IDE0044", "suggestion", false)
                .Result("CS0103", "error", "The name 'x' does not exist.", new SarifResultPlace(use, 7, 9))
                .Result("IDE0044", "error", "Make field readonly.", new SarifResultPlace(use, 3, 5))
                .Result("CA1050", "warning", "Declare types in namespaces.", new SarifResultPlace(use, 1, 1))
                .Result("IDE0051", "note", "Remove the unused member.", new SarifResultPlace(use, 5, 5))
                .Result("IDE0060", "warning", "Remove the unused parameter.")
                .Result("CA1822", "warning", "Mark members as static.", new SarifResultPlace(use, 9, 9) { Suppressed = true })
                .Closing("Consumer", 1)
                .ToString();
            var run = JsonSerializer.Deserialize(text, SarifJsonContext.Default.SarifLogDto).Runs[0];

            var findings = new SarifFindingBuilder(graph.Tree, new SystemFileSystem()).Build(run, unit);

            var ruleIds = new List<string>();
            var severities = new List<Severity>();
            var fileSeverities = new List<string>();
            var lines = new List<int>();

            foreach(var finding in findings)
            {
                ruleIds.Add(finding.RuleId);
                severities.Add(finding.Severity);
                fileSeverities.Add(finding.FileSeverity);

                if(finding.File != null)
                    lines.Add(finding.Line.Value);
            }

            Assert.Equal(_ruleIds, ruleIds);
            Assert.Equal(_severities, severities);
            Assert.Equal(_fileSeverities, fileSeverities);

            foreach(var finding in findings)
            {
                Assert.Equal("Consumer", finding.Project);
                Assert.Equal("net11.0", finding.TargetFramework);
            }

            Assert.Equal(_lines, lines);

            foreach(var finding in findings)
            {
                if(finding.File != null)
                    Assert.Equal("Consumer/Use.cs", finding.File);
            }

            Assert.Null(findings[4].File);
            Assert.Null(findings[4].Line);

            // a compiler error that is an error by default belongs to the build as a whole: no changed line is needed to keep it
            Assert.Equal(FindingSource.Compiler, findings[0].Source);
            Assert.Null(findings[0].Reach);
            Assert.Equal(FindingSource.EditorConfig, findings[1].Source);
            Assert.NotNull(findings[1].Reach);
        }
    }

    private static ProjectUnit ConsumerUnit(IReadOnlyList<ProjectUnit> units)
    {
        foreach(var unit in units)
        {
            if(string.CompareOrdinal(unit.Label, "Consumer (net11.0)") == 0)
                return unit;
        }

        throw new InvalidOperationException("The selection graph has no Consumer unit for net11.0.");
    }

    private static List<string> SortedLabels(string text)
    {
        if(text.Length == 0)
            return new List<string>();

        var labels = TextPieces.PiecesOf(text.AsSpan(), ';');

        StableSort.Sort(labels, string.CompareOrdinal);

        return labels;
    }
}