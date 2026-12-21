using System;
using CF.Core.Review;
using CF.Core.Texts;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>Checks that the settings reader and writer keep the metadata keys of commitfence.json: <c>$schema</c> and <c>requires</c>.</summary>
public sealed class SettingsMetadataTests
{
    private static string Address { get; } = "https://commitfence.com/schema/commitfence.schema.json";

    /// <summary>
    /// A top-level <c>$schema</c> key is read and kept first in the file when a rule is added, with no line inserted after
    /// it. A file without the key and without <c>requires</c> gains neither.
    /// </summary>
    [Fact]
    public void ASchemaKeyIsReadAndKeptFirstWithNoLineInsertedAfterIt()
    {
        using(var named = new RulesFixture($$"""{ "$schema": "{{Address}}", "rules": [] }"""))
        {
            using(var plain = new RulesFixture(/*lang=json,strict*/ """{ "rules": [] }"""))
            {
                Assert.Equal(Address, named.Settings().Schema);

                foreach(var fixture in new RulesFixture[] { named, plain })
                {
                    Assert.Equal(ExitCode.Passed, fixture.Commands.Run("rules", "add", "R", "--for", "method", "--title", "Rule", "--require", "lines=40").ExitCode);
                }

                var lines = TextPieces.PiecesOf(named.SettingsText(), '\n');

                Assert.Equal($"    \"$schema\": \"{Address}\",", lines[1]);
                Assert.Equal("    \"rules\": [", lines[2]);
                Assert.DoesNotContain("requires", named.SettingsText(), StringComparison.Ordinal);
                Assert.Null(named.Settings().Requires);
                Assert.Equal(Address, named.Settings().Schema);
                Assert.Equal("R", named.Settings().FindRule("R").Id);
                Assert.Null(plain.Settings().Schema);
                Assert.Null(plain.Settings().Requires);
                Assert.DoesNotContain("requires", plain.SettingsText(), StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// A save of the structure alone leaves the rest of the text as it was: <c>$schema</c> stays first with no line
    /// inserted after it, and a <c>requires</c> the file declares keeps its value and its rule text.
    /// </summary>
    [Fact]
    public void ASaveOfTheStructureLeavesTheSchemaAndAnExplicitRequiresAsTheyWere()
    {
        using(var structured = new RulesFixture($$"""
            {
                "$schema": "{{Address}}",
                "rules": []
            }
            """))
        {
            using(var ranged = new RulesFixture(/*lang=json,strict*/ """
            {
                "requires": "1.0.0.1",
                "rules": [ { "id": "A", "language": "csharp", "for": "method", "severity": "block", "title": "T", "where": { "parameterCount": { "atLeast": 1 } }, "forbid": true } ]
            }
            """))
            {
                foreach(var fixture in new RulesFixture[] { structured, ranged })
                {
                    Assert.Equal(ExitCode.Passed, fixture.Commands.Run("structure", "set", "add-module", "web").ExitCode);
                }

                var structuredLines = TextPieces.PiecesOf(structured.SettingsText(), '\n');

                Assert.Equal($"    \"$schema\": \"{Address}\",", structuredLines[1]);
                Assert.Equal("    \"rules\": [],", structuredLines[2]);
                Assert.DoesNotContain("requires", structured.SettingsText(), StringComparison.Ordinal);
                Assert.Null(structured.Settings().Requires);

                var rangedLines = TextPieces.PiecesOf(ranged.SettingsText(), '\n');

                Assert.Equal("    \"requires\": \"1.0.0.1\",", rangedLines[1]);
                Assert.Contains("\"parameterCount\": { \"atLeast\": 1 }", rangedLines[2], StringComparison.Ordinal);
                Assert.Equal("1.0.0.1", ranged.Settings().Requires);
            }
        }
    }
}