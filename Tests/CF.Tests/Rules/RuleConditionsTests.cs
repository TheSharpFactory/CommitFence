using System;
using System.Collections.Generic;
using System.Globalization;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CF.Languages.CSharp;
using CF.Languages.CSharp.Reader;
using CF.Tests.Rules.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>Checks comparison semantics and the ways a team reads, edits and runs new rule conditions.</summary>
public sealed class RuleConditionsTests
{
    private static readonly string[] _parameterBounds = new string[] { "parameterCount is at least 1", "parameterCount is at most 5" };

    private static readonly CSharpPropertyCase[] _csharpPropertyCases = new CSharpPropertyCase[]
    {
        new CSharpPropertyCase { Name = "generic class matching file name", FileName = "Order.cs", Source = "class Order<T> {}", ArtifactType = "class", PropertyName = "isNamedLikeFile", ExpectedValue = "true" },
        new CSharpPropertyCase { Name = "class not matching file name", FileName = "Order.Tests.cs", Source = "class Order {}", ArtifactType = "class", PropertyName = "isNamedLikeFile", ExpectedValue = "false" },
        new CSharpPropertyCase { Name = "nested class inside interface", FileName = "Order.cs", Source = "interface IOrder { class Order {} }", ArtifactType = "class", PropertyName = "isNested", ExpectedValue = "true" },
        new CSharpPropertyCase { Name = "top-level class after file-scoped namespace", FileName = "Order.cs", Source = "namespace Orders; class Order {}", ArtifactType = "class", PropertyName = "isNested", ExpectedValue = "false" },
        new CSharpPropertyCase { Name = "method with single return", FileName = "Order.cs", Source = "class Order { void Run() { return; } }", ArtifactType = "method", PropertyName = "nestingDepth", ExpectedValue = "0" },
        new CSharpPropertyCase { Name = "method with else-if chain and while", FileName = "Order.cs", Source = "class Order { void Run() { if(a) {} else if(b) {} else while(c) Run(); } }", ArtifactType = "method", PropertyName = "nestingDepth", ExpectedValue = "2" },
        new CSharpPropertyCase { Name = "method with try-catch-finally and while", FileName = "Order.cs", Source = "class Order { void Run() { try {} catch { while(a) Run(); } finally {} } }", ArtifactType = "method", PropertyName = "nestingDepth", ExpectedValue = "2" },
        new CSharpPropertyCase { Name = "method ignores nesting inside lambda and local function", FileName = "Order.cs", Source = "class Order { void Run() { F(() => { if(a) while(b) Run(); }); void Local() { if(a) while(b) Run(); } } }", ArtifactType = "method", PropertyName = "nestingDepth", ExpectedValue = "0" },
        new CSharpPropertyCase { Name = "file name from path", FileName = "Order.Tests.cs", Source = "// header\n\nnamespace Orders; record Order; interface IOrder {}", ArtifactType = "file", PropertyName = "name", ExpectedValue = "Order.Tests.cs" },
        new CSharpPropertyCase { Name = "file counts all declared types", FileName = "Order.cs", Source = "namespace A { class Order { record Nested; } namespace B { record Test; } } struct S {} interface I {} enum E {} delegate void D();", ArtifactType = "file", PropertyName = "typesInFile", ExpectedValue = "6" },
        new CSharpPropertyCase { Name = "file with no declarations has zero types", FileName = "Order.cs", Source = "// no declarations", ArtifactType = "file", PropertyName = "typesInFile", ExpectedValue = "0" }
    };

    /// <summary>
    /// The C# property case names checked by <see cref="ReadsNewCSharpPropertiesAndFindsFileRulesAtLineOne"/>.
    /// </summary>
    public static TheoryData<string> CSharpPropertyCaseNames { get; } = CreateCSharpPropertyCaseNames();

    /// <summary>
    /// Adding two conditions on one property that do not form a range is refused without changing settings.
    /// </summary>
    /// <param name="clause">The CLI clause option (<c>--where</c> or <c>--require</c>).</param>
    /// <param name="first">The first condition expression passed for the property.</param>
    /// <param name="second">The second condition expression passed for the same property.</param>
    /// <param name="ending">The expected ending hint in the error message.</param>
    [Theory]
    [InlineData("--require", "parameterCount>=1", "parameterCount!=3", "move one to where.")]
    [InlineData("--require", "parameterCount>=1", "parameterCount>=2", "move one to where.")]
    [InlineData("--require", "parameterCount=1", "parameterCount<=5", "move one to where.")]
    [InlineData("--where", "parameterCount<=5", "parameterCount<=6", "move one to require.")]
    public void RefusesTwoConditionsOnOnePropertyThatARangeDoesNotHold(string clause, string first, string second, string ending)
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var before = fixture.SettingsBytes();
            var result = fixture.Commands.Run("rules", "add", "LIMIT", "--for", "method", "--title", "Parameter count", clause, first, clause, second);

            Assert.Equal(ExitCode.BadSettingsOrUsage, result.ExitCode);
            Assert.Contains("A clause can hold one condition per property, or \"is at least\" with \"is at most\" as a range. Join the other conditions on parameterCount into one, or " + ending, result.Error, StringComparison.Ordinal);
            Assert.Equal(before, fixture.SettingsBytes());
        }
    }

    /// <summary>
    /// Each comparison operator matches or rejects the tested operands as specified.
    /// </summary>
    /// <param name="comparison">The comparison operator under test.</param>
    /// <param name="operands">The comma-separated expected operand values.</param>
    /// <param name="actual">The actual property value to test against the condition.</param>
    /// <param name="expected">Whether the condition should be satisfied.</param>
    [Theory]
    [InlineData(Comparison.Is, "one", "one", true)]
    [InlineData(Comparison.IsOneOf, "one,two", "two", true)]
    [InlineData(Comparison.IsNot, "one,two", "three", true)]
    [InlineData(Comparison.IsNot, "one,two", "two", false)]
    [InlineData(Comparison.AtMost, "40", "40", true)]
    [InlineData(Comparison.AtMost, "40", "41", false)]
    [InlineData(Comparison.AtLeast, "1", "1", true)]
    [InlineData(Comparison.AtLeast, "1", "0", false)]
    [InlineData(Comparison.Matches, "*Controller", "OrderController", true)]
    [InlineData(Comparison.Matches, "*Controller", "Ordercontroller", false)]
    [InlineData(Comparison.Matches, "*Controller", "OrderControllerTests", false)]
    [InlineData(Comparison.Matches, "a?c", "a.c", true)]
    [InlineData(Comparison.Matches, "a?c", "ac", false)]
    [InlineData(Comparison.Matches, "a.?", "abc", false)]
    [InlineData(Comparison.Matches, "**", "", true)]
    [InlineData(Comparison.Matches, "ab**?d*e", "ab1cd2e", true)]
    [InlineData(Comparison.Matches, "*a??b*c?d*", "aaabccdx", true)]
    [InlineData(Comparison.Matches, "*a??b*c?d*", "aaabccx", false)]
    [InlineData(Comparison.Matches, "*01234567890123456789012345678901234567890123456789012345678901234567?x*", "prefix01234567890123456789012345678901234567890123456789012345678901234567yx", true)]
    public void ComparesValues(Comparison comparison, string operands, string actual, bool expected)
    {
        var values = SplitValues(comparison, operands);
        var condition = new RuleCondition("property", comparison, values);

        Assert.Equal(expected, condition.IsMetBy(Value(comparison, actual)));
    }

    /// <summary>
    /// Valid JSON condition forms parse into their sentences and invalid forms report the exact line and column.
    /// </summary>
    /// <param name="entry">The JSON property entry inside the rule's <c>require</c> object.</param>
    /// <param name="expected">The pipe-separated condition sentences when valid, or the expected error substring when invalid.</param>
    /// <param name="invalidKey">The JSON token expected at the reported column when invalid, or <c>null</c> when valid.</param>
    [Theory]
    [InlineData(""" "lines": 40 """, "lines is 40", null)]
    [InlineData(""" "lines": [3, 40] """, "lines is one of 3, 40", null)]
    [InlineData(""" "lines": { "atMost": 40 } """, "lines is at most 40", null)]
    [InlineData(""" "lines": { "atLeast": 1, "atMost": 40 } """, "lines is at least 1|lines is at most 40", null)]
    [InlineData(""" "declaredAccess": { "matches": "pub*" } """, "declaredAccess matches pub*", null)]
    [InlineData(""" "name": { "not": "Run" } """, "name is not Run", null)]
    [InlineData(""" "name": { "not": ["Run"] } """, "name is none of Run", null)]
    [InlineData(""" "declaredAccess": { "not": ["internal", "protected"] } """, "declaredAccess is none of internal, protected", null)]
    [InlineData(""" "lines": { "below": 40 } """, "is not known", "\"below\"")]
    [InlineData(""" "lines": { "atMost": 40, "atMost": 20 } """, "given twice", "\"atMost\"")]
    [InlineData(""" "name": { "atMost": 40 } """, "cannot use 'atMost'", "\"atMost\"")]
    [InlineData(""" "isOverride": { "not": false } """, "cannot use 'not'", "\"not\"")]
    [InlineData(""" "lines": { "atMost": 4, "atLeast": 5 } """, "'atLeast' above 'atMost'", "\"atLeast\"")]
    [InlineData(""" "name": { "not": [] } """, "is empty", "\"not\"")]
    [InlineData(""" "name": { "matches": 40 } """, "takes text", "\"matches\"")]
    [InlineData(""" "lines": { "atMost": [40] } """, "takes a whole number", "\"atMost\"")]
    [InlineData(""" "lines": { "not": 3, "atMost": 8 } """, "Give one comparison", "\"lines\"")]
    [InlineData(""" "name": {} """, "Give one comparison", "\"name\"")]
    public void ReadsConditionFormsAndLocatesRefusals(string entry, string expected, string invalidKey)
    {
        var prefix = "      ";
        var text = """
            {"rules":[{"id":"R","language":"csharp","for":"method","severity":"block","title":"Rule","require":{
            """ + "\n" + prefix + entry + "\n}}]}";

        if(invalidKey == null)
        {
            var rule = Assert.Single(RulesFixture.Parse(text).Rules);

            Assert.Equal(SplitText(expected, '|'), ConditionSentences(rule.Require));
        }
        else
        {
            var error = (SettingsException)null;

            try
            {
                RulesFixture.Parse(text);
            }
            catch(SettingsException thrown)
            {
                error = thrown;
            }

            Assert.NotNull(error);
            Assert.Contains(expected, error.Message, StringComparison.Ordinal);
            Assert.Equal(2, error.Line);
            Assert.Equal(prefix.Length + entry.LastIndexOf(invalidKey, StringComparison.Ordinal) + 1, error.Column);
        }
    }

    /// <summary>
    /// Adding both range bounds writes one JSON object and keeps them readable after editing another clause.
    /// </summary>
    [Fact]
    public void WritesBothBoundsAsOnePropertyAndReadsThemAfterAnEdit()
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var commands = fixture.Commands;
            var added = commands.Run("rules", "add", "LIMIT", "--for", "method", "--title", "Parameter count",
                "--where", "name~*Controller", "--require", "parameterCount>=1", "--require", "parameterCount<=5");

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Contains("\"parameterCount\": { \"atLeast\": 1, \"atMost\": 5 }", fixture.SettingsText(), StringComparison.Ordinal);

            var changed = commands.Run("rules", "set", "LIMIT", "--where", "name!=Test,Demo");

            Assert.Equal(ExitCode.Passed, changed.ExitCode);

            var rule = Assert.Single(fixture.Settings().Rules);

            Assert.Equal("name is none of Test, Demo", RuleSentence.Condition(Assert.Single(rule.Where)));
            Assert.Equal(_parameterBounds, ConditionSentences(rule.Require));
            Assert.Contains("parameter count is at least 1 and parameter count is at most 5", commands.Run("rules", "list").Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The C# reader computes class, method, and file properties and evaluates file rules at line one.
    /// </summary>
    /// <param name="caseName">The name of the C# property case to run.</param>
    [Theory]
    [MemberData(nameof(CSharpPropertyCaseNames))]
    public void ReadsNewCSharpPropertiesAndFindsFileRulesAtLineOne(string caseName)
    {
        var testCase = FindCSharpPropertyCase(caseName);
        var file = new CodeFile("src/" + testCase.FileName, "csharp", testCase.Source);
        var artifacts = new CSharpCodeReader().Read(file);
        var artifact = FindSingleArtifact(artifacts, testCase.ArtifactType);
        var foundProperty = artifact.FindProperty(testCase.PropertyName);
        var actualValue = foundProperty == null ? null : foundProperty.Value.ToString();

        Assert.Equal(testCase.ExpectedValue, actualValue);
        if(string.CompareOrdinal(testCase.ArtifactType, "file") == 0)
        {
            var rule = Assert.Single(RulesFixture.Parse(/*lang=json,strict*/ """{"rules":[{"id":"F","language":"csharp","for":"file","severity":"warn","title":"File rule","forbid":true}]}""").Rules);
            var finding = Assert.Single(RuleEvaluator.Evaluate(rule, artifacts));

            Assert.Equal(1, finding.Line);
            Assert.Single(ReachFilter.Keep(new Core.Findings.Finding[] { finding }, new ChangedFile
            {
                Path = file.Path,
                Language = file.Language,
                Status = ChangeStatus.Modified,
                ChangedLines = new LineRange[] { LineRange.ForLines(3, 3) }
            }));
            Assert.Single(ReachFilter.Keep(new Core.Findings.Finding[] { finding }, new ChangedFile
            {
                Path = file.Path,
                Language = file.Language,
                Status = ChangeStatus.Modified,
                ChangedLines = new LineRange[] { LineRange.ForRemovalAfter(0) }
            }));
            Assert.Empty(ReachFilter.Keep(new Core.Findings.Finding[] { finding }, new ChangedFile
            {
                Path = file.Path,
                Language = file.Language,
                Status = ChangeStatus.Modified,
                ChangedLines = Array.Empty<LineRange>()
            }));
        }
    }

    /// <summary>
    /// Adding rules that require newer features raises the settings version floor only when needed, and removing does not lower it.
    /// </summary>
    /// <param name="header">Optional initial JSON fields before <c>"rules"</c>.</param>
    /// <param name="type">The artifact type passed to <c>--for</c>.</param>
    /// <param name="condition">The requirement condition passed to <c>--require</c>.</param>
    /// <param name="requires">The expected <c>requires</c> version floor in settings, or <c>null</c> when none is set.</param>
    [Theory]
    [InlineData("", "method", "lines<=40", "1.0.0.6")]
    [InlineData(""" "requires": "1.0.0.5", """, "method", "nestingDepth=2", "1.0.0.6")]
    [InlineData("", "class", "isNested=false", "1.0.0.6")]
    [InlineData("", "class", "isNamedLikeFile=true", "1.0.0.6")]
    [InlineData("", "file", "name=Order.cs", "1.0.0.6")]
    [InlineData(""" "requires": "2.0", """, "file", "typesInFile<=1", "2.0")]
    [InlineData("", "method", "lines=40", null)]
    public void WritingNewFeaturesRaisesTheVersionFloorOnlyWhenNeeded(string header, string type, string condition, string requires)
    {
        using(var fixture = new RulesFixture("{" + header + """ "rules": [] }"""))
        {
            var added = fixture.Commands.Run("rules", "add", "R", "--for", type, "--title", "Rule", "--require", condition);

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal(requires, fixture.Settings().Requires);
            Assert.Equal(ExitCode.Passed, fixture.Commands.Run("rules", "remove", "R").ExitCode);
            Assert.Equal(requires, fixture.Settings().Requires);
        }
    }

    /// <summary>
    /// Trying a rule that inspects file names fails on pasted code without a path and succeeds when a file name is given.
    /// </summary>
    /// <param name="artifact">The artifact type targeted by the rule.</param>
    /// <param name="conditions">The JSON <c>where</c>/<c>require</c> clauses of the rule.</param>
    [Theory]
    [InlineData("class", """ "require":{"isNamedLikeFile":true} """)]
    [InlineData("file", """ "where":{"name":{"matches":"*.cs"}},"require":{"typesInFile":{"atLeast":1}} """)]
    public void TryRuleNeedsAFileNameForConditionsThatReadIt(string artifact, string conditions)
    {
        var source = "class Order {}";
        var refusal = "This rule reads the file's name, so it cannot be tried on pasted code. Try it on a file with commitfence rules try NAME <file>.";

        using(var fixture = new RulesFixture($$"""{"rules":[{"id":"NAME","language":"csharp","for":"{{artifact}}","severity":"block","title":"File name",{{conditions}}}]}"""))
        {
            var data = fixture.Commands.DataFolder;
            var files = new SystemFileSystem();
            var languages = new List<ILanguage> { new CSharpLanguage(new FakeDotnet(fixture.Folder), files, data) };
            var service = new RuleService(files, new FileSettingsLock(data), languages);
            var fromPaste = service.TryRule(fixture.SettingsPath, "NAME", source, null);
            var fromFile = service.TryRule(fixture.SettingsPath, "NAME", source, "src/Order.cs");

            Assert.Equal(TryStatus.NeedsFileName, fromPaste.Status);
            Assert.Empty(fromPaste.Verdicts);
            Assert.Equal(refusal, fromPaste.Reason);
            Assert.Equal(TryStatus.Tried, fromFile.Status);
            Assert.Equal(TryOutcome.FollowsIt, Assert.Single(fromFile.Verdicts).Outcome);
        }
    }

    private static TheoryData<string> CreateCSharpPropertyCaseNames()
    {
        var names = new TheoryData<string>();

        foreach(var testCase in _csharpPropertyCases)
        {
            names.Add(testCase.Name);
        }

        return names;
    }

    private static CSharpPropertyCase FindCSharpPropertyCase(string caseName)
    {
        foreach(var testCase in _csharpPropertyCases)
        {
            if(string.CompareOrdinal(testCase.Name, caseName) == 0)
                return testCase;
        }

        throw new InvalidOperationException("Unknown C# property case: " + caseName);
    }

    private static List<PropertyValue> SplitValues(Comparison comparison, string operands)
    {
        var values = new List<PropertyValue>();
        var remaining = operands.AsSpan();

        while(true)
        {
            var comma = remaining.IndexOf(',');

            if(comma < 0)
            {
                values.Add(Value(comparison, remaining.ToString()));
                return values;
            }

            values.Add(Value(comparison, remaining.Slice(0, comma).ToString()));
            remaining = remaining.Slice(comma + 1);
        }
    }

    private static List<string> SplitText(string text, char separator)
    {
        var parts = new List<string>();
        var remaining = text.AsSpan();

        while(true)
        {
            var index = remaining.IndexOf(separator);

            if(index < 0)
            {
                parts.Add(remaining.ToString());
                return parts;
            }

            parts.Add(remaining.Slice(0, index).ToString());
            remaining = remaining.Slice(index + 1);
        }
    }

    private static List<string> ConditionSentences(IReadOnlyList<RuleCondition> conditions)
    {
        var sentences = new List<string>(conditions.Count);

        foreach(var condition in conditions)
        {
            sentences.Add(RuleSentence.Condition(condition));
        }

        return sentences;
    }

    private static Artifact FindSingleArtifact(IReadOnlyList<Artifact> artifacts, string type)
    {
        var matches = new List<Artifact>();

        foreach(var candidate in artifacts)
        {
            if(string.CompareOrdinal(candidate.Type, type) == 0)
                matches.Add(candidate);
        }

        return Assert.Single(matches);
    }

    private static PropertyValue Value(Comparison comparison, string text)
    {
        if(comparison == Comparison.AtLeast || comparison == Comparison.AtMost)
            return PropertyValue.FromNumber(long.Parse(text, CultureInfo.InvariantCulture));

        return PropertyValue.FromText(text);
    }
}