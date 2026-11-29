using System.Collections.Generic;
using System.IO;
using CF.Core.Changes;
using CF.Core.Code;
using CF.Core.Review;
using CF.Languages.CSharp.Reader;
using CF.Tests.Rules.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>
/// Checks property and indexer artifacts, method and constructor documentation completeness, version floor, and 1.0.0.7 compatibility.
/// </summary>
public sealed class PropertyAndDocumentationTests
{
    /// <summary>
    /// Reads basic property attributes, modifiers, access levels, and containing types.
    /// </summary>
    [Fact]
    public void ReadsPropertyBasicPropertiesModifiersAndContainingTypes()
    {
        var source = """
            public class Sample
            {
                /// <summary>The limit.</summary>
                public static int MaxCount { get; } = 5;

                [Obsolete]
                public string Name { get; private set; }

                public int Total
                {
                    get
                    {
                        return 1;
                    }
                }
            }

            internal record struct Point
            {
                public int X { get; init; }
            }
            """;

        var properties = FilterByType(Read(source), "property");

        Assert.Equal(4, properties.Count);

        var maxCount = properties[0];

        Assert.Equal("MaxCount", Text(maxCount, "name"));
        Assert.Equal("public", Text(maxCount, "writtenAccess"));
        Assert.Equal("public static", Text(maxCount, "modifiers"));
        Assert.True(Flag(maxCount, "isStatic"));
        Assert.False(Flag(maxCount, "isOverride"));
        Assert.Equal("class", Text(maxCount, "containingType"));
        Assert.Equal("public", Text(maxCount, "containingTypeWrittenAccess"));
        Assert.True(Flag(maxCount, "documentationPresent"));
        Assert.Equal("none", Text(maxCount, "setterAccess"));
        Assert.False(Flag(maxCount, "hasInit"));
        Assert.Equal(1, Number(maxCount, "lines"));

        var nameProperty = properties[1];

        Assert.Equal("Name", Text(nameProperty, "name"));
        Assert.Equal("public", Text(nameProperty, "writtenAccess"));
        Assert.Equal("public", Text(nameProperty, "modifiers"));
        Assert.False(Flag(nameProperty, "isStatic"));
        Assert.False(Flag(nameProperty, "isOverride"));
        Assert.False(Flag(nameProperty, "documentationPresent"));
        Assert.Equal("private", Text(nameProperty, "setterAccess"));
        Assert.False(Flag(nameProperty, "hasInit"));
        Assert.Equal(2, Number(nameProperty, "lines"));

        var totalProperty = properties[2];

        Assert.Equal("Total", Text(totalProperty, "name"));
        Assert.Equal("none", Text(totalProperty, "setterAccess"));
        Assert.False(Flag(totalProperty, "hasInit"));
        Assert.Equal(7, Number(totalProperty, "lines"));

        var pointX = properties[3];

        Assert.Equal("X", Text(pointX, "name"));
        Assert.Equal("record", Text(pointX, "containingType"));
        Assert.Equal("internal", Text(pointX, "containingTypeWrittenAccess"));
        Assert.Equal("public", Text(pointX, "setterAccess"));
        Assert.True(Flag(pointX, "hasInit"));
    }

    /// <summary>
    /// Reads override and explicit interface property declarations and setter visibility.
    /// </summary>
    [Fact]
    public void ReadsOverridePropertyAndExplicitInterfaceProperty()
    {
        var source = """
            internal class CustomEnumerator : BaseEnumerator, IEnumerator
            {
                protected override int Limit { get; set; }

                object IEnumerator.Current
                {
                    get
                    {
                        return null;
                    }
                }

                int ICustom.Value { get; set; }
            }
            """;

        var properties = FilterByType(Read(source), "property");

        Assert.Equal(3, properties.Count);

        var overrideProperty = properties[0];

        Assert.Equal("Limit", Text(overrideProperty, "name"));
        Assert.Equal("protected", Text(overrideProperty, "writtenAccess"));
        Assert.Equal("protected override", Text(overrideProperty, "modifiers"));
        Assert.True(Flag(overrideProperty, "isOverride"));
        Assert.Equal("internal", Text(overrideProperty, "containingTypeWrittenAccess"));
        Assert.Equal("protected", Text(overrideProperty, "setterAccess"));

        var explicitGetOnly = properties[1];

        Assert.Equal("Current", Text(explicitGetOnly, "name"));
        Assert.Equal("none", Text(explicitGetOnly, "writtenAccess"));
        Assert.Equal(string.Empty, Text(explicitGetOnly, "modifiers"));
        Assert.False(Flag(explicitGetOnly, "isOverride"));
        Assert.Equal("none", Text(explicitGetOnly, "setterAccess"));

        var explicitWithSetter = properties[2];

        Assert.Equal("Value", Text(explicitWithSetter, "name"));
        Assert.Equal("none", Text(explicitWithSetter, "writtenAccess"));
        Assert.Equal("private", Text(explicitWithSetter, "setterAccess"));
    }

    /// <summary>
    /// Verifies setter access inheritance across interfaces, structs, and records.
    /// </summary>
    [Fact]
    public void ReadsSetterAccessInheritanceInClassStructRecordAndInterface()
    {
        var source = """
            public interface IContract
            {
                int ReadOnly { get; }
                int Open { get; set; }
                int Initialized { get; init; }
                int Narrowed { get; internal set; }
                protected int ProtectedProp { get; set; }
            }

            public struct Entry
            {
                int DefaultPrivate { get; set; }
                public int InheritedPublic { get; set; }
                public int PrivateInit { get; private init; }
                public int ExpressionBodied => 42;
                public int WriteOnly { set { } }
            }

            public record Item
            {
                int DefaultRecordSetter { get; init; }
                public int ProtectedInternalSetter { get; protected internal set; }
                public int PrivateProtectedSetter { get; private protected set; }
            }
            """;

        var properties = FilterByType(Read(source), "property");

        Assert.Equal(13, properties.Count);

        Assert.Equal("interface", Text(properties[0], "containingType"));
        Assert.Equal("none", Text(properties[0], "setterAccess"));
        Assert.False(Flag(properties[0], "hasInit"));

        Assert.Equal("none", Text(properties[1], "writtenAccess"));
        Assert.Equal("public", Text(properties[1], "setterAccess"));
        Assert.False(Flag(properties[1], "hasInit"));

        Assert.Equal("none", Text(properties[2], "writtenAccess"));
        Assert.Equal("public", Text(properties[2], "setterAccess"));
        Assert.True(Flag(properties[2], "hasInit"));

        Assert.Equal("internal", Text(properties[3], "setterAccess"));
        Assert.Equal("protected", Text(properties[4], "setterAccess"));

        Assert.Equal("struct", Text(properties[5], "containingType"));
        Assert.Equal("none", Text(properties[5], "writtenAccess"));
        Assert.Equal("private", Text(properties[5], "setterAccess"));

        Assert.Equal("public", Text(properties[6], "setterAccess"));

        Assert.Equal("private", Text(properties[7], "setterAccess"));
        Assert.True(Flag(properties[7], "hasInit"));

        Assert.Equal("none", Text(properties[8], "setterAccess"));
        Assert.False(Flag(properties[8], "hasInit"));

        Assert.Equal("public", Text(properties[9], "setterAccess"));
        Assert.False(Flag(properties[9], "hasInit"));

        Assert.Equal("record", Text(properties[10], "containingType"));
        Assert.Equal("private", Text(properties[10], "setterAccess"));
        Assert.True(Flag(properties[10], "hasInit"));

        Assert.Equal("protected internal", Text(properties[11], "setterAccess"));
        Assert.Equal("private protected", Text(properties[12], "setterAccess"));
    }

    /// <summary>
    /// Reads indexers as property artifacts named <c>this</c> with their access and line counts.
    /// </summary>
    [Fact]
    public void ReadsIndexerAsPropertyNamedThis()
    {
        var source = """
            public class Table
            {
                /// <summary>Gets or sets an entry.</summary>
                public string this[int index]
                {
                    get
                    {
                        return string.Empty;
                    }
                    private set
                    {
                    }
                }

                int this[string key] => 0;
            }

            public interface ITable
            {
                string this[int index] { get; set; }
            }
            """;

        var properties = FilterByType(Read(source), "property");

        Assert.Equal(3, properties.Count);

        var publicIndexer = properties[0];

        Assert.Equal("this", Text(publicIndexer, "name"));
        Assert.Equal("public", Text(publicIndexer, "writtenAccess"));
        Assert.Equal("private", Text(publicIndexer, "setterAccess"));
        Assert.False(Flag(publicIndexer, "hasInit"));
        Assert.True(Flag(publicIndexer, "documentationPresent"));
        Assert.Equal("class", Text(publicIndexer, "containingType"));
        Assert.Equal("public", Text(publicIndexer, "containingTypeWrittenAccess"));
        Assert.Equal(10, Number(publicIndexer, "lines"));

        var expressionIndexer = properties[1];

        Assert.Equal("this", Text(expressionIndexer, "name"));
        Assert.Equal("none", Text(expressionIndexer, "writtenAccess"));
        Assert.Equal("none", Text(expressionIndexer, "setterAccess"));
        Assert.False(Flag(expressionIndexer, "documentationPresent"));
        Assert.Equal(1, Number(expressionIndexer, "lines"));

        var interfaceIndexer = properties[2];

        Assert.Equal("this", Text(interfaceIndexer, "name"));
        Assert.Equal("interface", Text(interfaceIndexer, "containingType"));
        Assert.Equal("none", Text(interfaceIndexer, "writtenAccess"));
        Assert.Equal("public", Text(interfaceIndexer, "setterAccess"));
    }

    /// <summary>
    /// Includes the enclosing type header and attribute-adjacent doc comments in property reach.
    /// </summary>
    [Fact]
    public void PropertyReachIncludesContainingTypeHeaderAndAttributeAwareDocumentation()
    {
        var source = """
            public class Sample
            {
                /// <summary>Above attribute.</summary>
                [Obsolete]
                public int First { get; }

                [Obsolete]
                /// <summary>Below attribute.</summary>
                public int this[int index] { get { return index; } }
            }
            """;

        var properties = FilterByType(Read(source), "property");

        Assert.Equal(2, properties.Count);

        var firstHeader = Assert.Single(properties[0].Reach.DependsOn);

        Assert.Equal(1, firstHeader.StartLine);
        Assert.Equal(3, Assert.IsType<SourceSpan>(properties[0].Reach.Documentation).StartLine);
        Assert.True(Flag(properties[0], "documentationPresent"));

        var secondHeader = Assert.Single(properties[1].Reach.DependsOn);

        Assert.Equal(1, secondHeader.StartLine);
        Assert.Equal(8, Assert.IsType<SourceSpan>(properties[1].Reach.Documentation).StartLine);
        Assert.True(Flag(properties[1], "documentationPresent"));
    }

    /// <summary>
    /// Evaluates <c>documentationComplete</c> on methods with missing docs or top-level vs nested <c>inheritdoc</c> tags.
    /// </summary>
    [Fact]
    public void MethodDocumentationCompleteHandlesNoDocAndAllInheritDocSpellings()
    {
        var source = """
            public class Sample
            {
                public void Undocumented()
                {
                }

                /// <inheritdoc/>
                public int CompactInheritDoc(int count)
                {
                    return count;
                }

                /// <inheritdoc />
                public int SpacedInheritDoc(int count)
                {
                    return count;
                }

                /// <inheritdoc cref="Sample.CompactInheritDoc(int)"/>
                public int CrefInheritDoc(int count)
                {
                    return count;
                }

                /// <inheritdoc></inheritdoc>
                public int PairedInheritDoc(int count)
                {
                    return count;
                }

                /// <remarks>Extra detail.</remarks>
                /// <inheritdoc />
                public int NextToOtherElements(int count)
                {
                    return count;
                }

                /// <remarks>See <inheritdoc /> inside remarks.</remarks>
                public void NestedInheritDocOnly()
                {
                }
            }
            """;

        var methods = FilterByType(Read(source), "method");

        Assert.Equal(7, methods.Count);
        Assert.False(Flag(methods[0], "documentationComplete"));
        Assert.True(Flag(methods[1], "documentationComplete"));
        Assert.True(Flag(methods[2], "documentationComplete"));
        Assert.True(Flag(methods[3], "documentationComplete"));
        Assert.True(Flag(methods[4], "documentationComplete"));
        Assert.True(Flag(methods[5], "documentationComplete"));
        Assert.False(Flag(methods[6], "documentationComplete"));
    }

    /// <summary>
    /// Evaluates <c>documentationComplete</c> on methods for summaries, parameters, type parameters, and return tags.
    /// </summary>
    [Fact]
    public void MethodDocumentationCompleteChecksSummaryParamsTypeParamsAndReturns()
    {
        var source = """
            using System.Threading.Tasks;

            public class Sample
            {
                /// <summary>Runs with escaped parameter.</summary>
                /// <param name="event">The event id.</param>
                public void EscapedParam(int @event)
                {
                }

                /// <summary>Wrong case parameter name.</summary>
                /// <param name="Event">The event id.</param>
                public void WrongCaseParam(int @event)
                {
                }

                /// <summary>Missing summary is incomplete.</summary>
                public void VoidWithSummary()
                {
                }

                /// <param name="value">Only param, no summary.</param>
                public void MissingSummary(int value)
                {
                }

                /// <summary>Generic missing typeparam.</summary>
                /// <param name="item">The item.</param>
                public void GenericMissingTypeParam<T>(T item)
                {
                }

                /// <summary>Generic complete.</summary>
                /// <typeparam name="T">The element type.</typeparam>
                /// <param name="item">The item.</param>
                /// <returns>The item.</returns>
                public T GenericComplete<T>(T item)
                {
                    return item;
                }

                /// <summary>Async task without returns.</summary>
                public Task PlainTask()
                {
                    return Task.CompletedTask;
                }

                /// <summary>Qualified task without returns.</summary>
                public System.Threading.Tasks.Task QualifiedTask()
                {
                    return Task.CompletedTask;
                }

                /// <summary>Plain value task without returns.</summary>
                public ValueTask PlainValueTask()
                {
                    return ValueTask.CompletedTask;
                }

                /// <summary>Generic task missing returns.</summary>
                public Task<int> GenericTaskMissingReturns()
                {
                    return Task.FromResult(1);
                }

                /// <summary>Generic task with returns.</summary>
                /// <returns>The count.</returns>
                public Task<int> GenericTaskWithReturns()
                {
                    return Task.FromResult(1);
                }

                /// <summary>Generic value task missing returns.</summary>
                public ValueTask<string> GenericValueTaskMissingReturns()
                {
                    return ValueTask.FromResult(string.Empty);
                }

                /// <summary>Int method missing returns.</summary>
                public int IntMissingReturns()
                {
                    return 0;
                }

                /** <summary>Multi-line doc comment.</summary>
                    <param name="x">The value.</param>
                    <returns>The result.</returns> */
                public int MultiLineDoc(int x)
                {
                    return x;
                }
            }
            """;

        var methods = FilterByType(Read(source), "method");

        Assert.Equal(14, methods.Count);
        Assert.True(Flag(methods[0], "documentationComplete"));
        Assert.False(Flag(methods[1], "documentationComplete"));
        Assert.True(Flag(methods[2], "documentationComplete"));
        Assert.False(Flag(methods[3], "documentationComplete"));
        Assert.False(Flag(methods[4], "documentationComplete"));
        Assert.True(Flag(methods[5], "documentationComplete"));
        Assert.True(Flag(methods[6], "documentationComplete"));
        Assert.True(Flag(methods[7], "documentationComplete"));
        Assert.True(Flag(methods[8], "documentationComplete"));
        Assert.False(Flag(methods[9], "documentationComplete"));
        Assert.True(Flag(methods[10], "documentationComplete"));
        Assert.False(Flag(methods[11], "documentationComplete"));
        Assert.False(Flag(methods[12], "documentationComplete"));
        Assert.True(Flag(methods[13], "documentationComplete"));
    }

    /// <summary>
    /// Evaluates <c>documentationComplete</c> on constructors for missing docs, <c>inheritdoc</c>, summary, and parameters.
    /// </summary>
    [Fact]
    public void ConstructorDocumentationCompleteChecksNoDocInheritDocSummaryAndParams()
    {
        var source = """
            public class Sample
            {
                public Sample()
                {
                }

                /// <summary>Default constructor.</summary>
                public Sample(int a)
                {
                }

                /// <summary>Documented parameter.</summary>
                /// <param name="event">The event id.</param>
                public Sample(string @event)
                {
                }

                /// <inheritdoc />
                public Sample(int a, int b)
                {
                }

                /// <param name="a">Missing summary.</param>
                public Sample(double a)
                {
                }

                /// <summary>Parameterless documented.</summary>
                static Sample()
                {
                }
            }
            """;

        var constructors = FilterByType(Read(source), "constructor");

        Assert.Equal(6, constructors.Count);
        Assert.False(Flag(constructors[0], "documentationComplete"));
        Assert.False(Flag(constructors[1], "documentationComplete"));
        Assert.True(Flag(constructors[2], "documentationComplete"));
        Assert.True(Flag(constructors[3], "documentationComplete"));
        Assert.False(Flag(constructors[4], "documentationComplete"));
        Assert.True(Flag(constructors[5], "documentationComplete"));
    }

    /// <summary>
    /// Adding rules that reference property or documentation completeness raises <c>requires</c> to 1.0.0.8.
    /// </summary>
    /// <param name="type">The target artifact type.</param>
    /// <param name="condition">The condition expression passed to <c>--require</c>.</param>
    [Theory]
    [InlineData("property", "writtenAccess=public")]
    [InlineData("property", "setterAccess=private")]
    [InlineData("property", "hasInit=false")]
    [InlineData("method", "documentationComplete=true")]
    [InlineData("constructor", "documentationComplete=true")]
    public void RulesUsingPropertyOrDocumentationCompleteAskForVersion1008(string type, string condition)
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var added = fixture.Commands.Run("rules", "add", "R", "--for", type, "--title", "Rule", "--require", condition);

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("1.0.0.8", fixture.Settings().Requires);
        }
    }

    /// <summary>
    /// Evaluates director target rules for property access and member documentation completeness in a full review.
    /// </summary>
    [Fact]
    public void DirectorTargetRulesEvaluatePropertiesAndDocumentationComplete()
    {
        var settings = /*lang=json,strict*/ """
            {
                "rules": [
                    {
                        "id": "CR25-3",
                        "language": "csharp",
                        "for": "property",
                        "severity": "block",
                        "title": "Internal types only have public or private properties",
                        "where": {
                            "containingTypeWrittenAccess": "internal",
                            "isOverride": false,
                            "writtenAccess": { "not": "none" }
                        },
                        "require": { "writtenAccess": ["public", "private"] }
                    },
                    {
                        "id": "CR26-4",
                        "language": "csharp",
                        "for": "property",
                        "severity": "block",
                        "title": "Public properties in public types need documentation",
                        "where": {
                            "writtenAccess": "public",
                            "containingTypeWrittenAccess": "public"
                        },
                        "require": { "documentationPresent": true }
                    },
                    {
                        "id": "CR26-5",
                        "language": "csharp",
                        "for": "method",
                        "severity": "block",
                        "title": "Method documentation must be complete",
                        "where": { "documentationPresent": true },
                        "require": { "documentationComplete": true }
                    },
                    {
                        "id": "CR26-6",
                        "language": "csharp",
                        "for": "constructor",
                        "severity": "block",
                        "title": "Constructor documentation must be complete",
                        "where": { "documentationPresent": true },
                        "require": { "documentationComplete": true }
                    }
                ]
            }
            """;

        var source = """
            using System.Collections;
            using System.Threading.Tasks;

            internal class InternalBox : IEnumerator
            {
                public int AllowedPublic { get; }
                private int AllowedPrivate { get; }
                internal int ForbiddenInternal { get; }
                protected override int AllowedOverride { get; }
                object IEnumerator.Current { get { return null; } }
            }

            public class PublicBox
            {
                /// <summary>Documented property.</summary>
                public int GoodProperty { get; }

                public int UndocumentedProperty { get; }

                /// <summary>Incomplete constructor.</summary>
                public PublicBox(int count)
                {
                }

                /// <summary>Complete async method.</summary>
                public Task GoodTask()
                {
                    return Task.CompletedTask;
                }

                /// <summary>Incomplete generic task.</summary>
                public Task<int> BadTask()
                {
                    return Task.FromResult(1);
                }

                public void UndocumentedIgnored()
                {
                }
            }
            """;

        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, "commitfence.json", settings);
            TreeFiles.Write(tree, "src/Sample.cs", source);

            var harness = ReviewHarness.ForCSharp(new FakeDotnet(tree), Path.Combine(folder.Path, "data"), new FolderSnapshots(tree), new EmptyTreeGit());
            var files = new List<ChangedFile>
            {
                new ChangedFile
                {
                    Path = "src/Sample.cs",
                    Language = "csharp",
                    Status = ChangeStatus.Added,
                    ChangedLines = new List<LineRange> { LineRange.ForWholeFile() }
                }
            };

            var review = harness.Review(ChangeSet.ForWholeReview(new ChangeSetRequest
            {
                Label = "whole tree",
                BeforeTree = "before",
                Tree = "after",
                Files = files,
                Note = string.Empty
            }));

            Assert.Equal(ExitCode.Blocked, review.ExitCode);
            Assert.Equal(4, review.Findings.Count);
            Assert.Equal(1, CountFindings(review, "CR25-3"));
            Assert.Equal(1, CountFindings(review, "CR26-4"));
            Assert.Equal(1, CountFindings(review, "CR26-5"));
            Assert.Equal(1, CountFindings(review, "CR26-6"));
        }
    }

    /// <summary>
    /// Existing repositories without the newer property or documentation rules keep reviewing identically.
    /// </summary>
    [Fact]
    public void RepositoryWithoutNewRulesReviewsUnchanged()
    {
        var settings = /*lang=json,strict*/ """
            {
                "rules": [
                    {
                        "id": "TEAM010",
                        "language": "csharp",
                        "for": "if-statement",
                        "severity": "block",
                        "title": "No braces around a single-line if",
                        "where": { "statementsInBody": 1, "bodyFitsOnOneLine": true },
                        "require": { "braces": false }
                    },
                    {
                        "id": "M01",
                        "language": "csharp",
                        "for": "method",
                        "severity": "block",
                        "title": "Short methods",
                        "require": { "lines": { "atMost": 20 } }
                    }
                ]
            }
            """;

        var source = """
            public class Sample
            {
                public int UndocumentedProperty { get; set; }

                public int this[int index] { get { return index; } }

                /// <summary>Incomplete doc.</summary>
                public Sample(int count)
                {
                }

                /// <summary>Incomplete method doc.</summary>
                public int Run(int value)
                {
                    if(value > 0)
                    {
                        return value;
                    }

                    return 0;
                }
            }
            """;

        using(var folder = new TestFolder())
        {
            var tree = Path.Combine(folder.Path, "tree");

            TreeFiles.Write(tree, "commitfence.json", settings);
            TreeFiles.Write(tree, "src/Sample.cs", source);

            var harness = ReviewHarness.ForCSharp(new FakeDotnet(tree), Path.Combine(folder.Path, "data"), new FolderSnapshots(tree), new EmptyTreeGit());
            var files = new List<ChangedFile>
            {
                new ChangedFile
                {
                    Path = "src/Sample.cs",
                    Language = "csharp",
                    Status = ChangeStatus.Added,
                    ChangedLines = new List<LineRange> { LineRange.ForWholeFile() }
                }
            };

            var review = harness.Review(ChangeSet.ForWholeReview(new ChangeSetRequest
            {
                Label = "whole tree",
                BeforeTree = "before",
                Tree = "after",
                Files = files,
                Note = string.Empty
            }));

            Assert.Equal(ExitCode.Blocked, review.ExitCode);
            Assert.Equal(ReviewOutcome.Blocked, review.Outcome);
            Assert.Empty(review.Skipped);
            var finding = Assert.Single(review.Findings);

            Assert.Equal("TEAM010", finding.RuleId);
            Assert.Equal("src/Sample.cs", finding.File);
        }
    }

    private static IReadOnlyList<Artifact> Read(string source)
    {
        return new CSharpCodeReader().Read(new CodeFile("src/Sample.cs", "csharp", source));
    }

    private static List<Artifact> FilterByType(IReadOnlyList<Artifact> artifacts, string type)
    {
        var matches = new List<Artifact>();

        for(var i = 0; i < artifacts.Count; i++)
        {
            if(string.CompareOrdinal(artifacts[i].Type, type) == 0)
                matches.Add(artifacts[i]);
        }

        return matches;
    }

    private static int CountFindings(ReviewResult review, string ruleId)
    {
        var count = 0;

        for(var i = 0; i < review.Findings.Count; i++)
        {
            if(string.CompareOrdinal(review.Findings[i].RuleId, ruleId) == 0)
                count++;
        }

        return count;
    }

    private static string Text(Artifact artifact, string property)
    {
        var found = artifact.FindProperty(property);

        Assert.NotNull(found);
        return found.Value.Text;
    }

    private static bool Flag(Artifact artifact, string property)
    {
        var found = artifact.FindProperty(property);

        Assert.NotNull(found);
        return found.Value.Flag;
    }

    private static long Number(Artifact artifact, string property)
    {
        var found = artifact.FindProperty(property);

        Assert.NotNull(found);
        return found.Value.Number;
    }
}