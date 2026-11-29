using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CF.Core.Review;
using CF.Core.Rules.Settings;
using CF.Core.Services;
using CF.Languages.CSharp.Catalog;
using CF.Tests.Rules.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>Checks the JSON Schema of commitfence.json against the catalog and against what the settings reader accepts.</summary>
public sealed class SettingsSchemaTests
{
    private static string WriteVariable { get; } = "CF_WRITE_SCHEMA";
    private static string Address { get; } = "https://commitfence.com/schema/commitfence.schema.json";
    private static string AllFeatures { get; } = /*lang=json,strict*/ """
        {
            "$schema": "https://commitfence.com/schema/commitfence.schema.json",
            "requires": "1.0.0.8",
            "strictness": { "error": "block", "warning": "warn", "suggestion": "off" },
            "extends": ["../team/commitfence.json", "C:/shared/rules.json"],
            "rules": [
                { "id": "S1", "enabled": false },
                {
                    "id": "A1", "language": "csharp", "for": "method", "severity": "warn", "enabled": false, "title": "Parameters and names",
                    "where": { "parameterCount": { "atLeast": 1, "atMost": 5 }, "name": { "matches": "Get*" }, "isOverride": [true, false], "writtenAccess": { "not": ["none", "private"] }, "lines": [3, 4] },
                    "require": { "declaredAccess": { "matches": "pub*" }, "attributes": { "not": "Obsolete" } },
                    "paths": ["src/**"], "message": "Look again.", "why": "Because."
                },
                { "id": "A2", "language": "csharp", "for": "usage", "severity": "block", "title": "No clock", "where": { "target": "System.DateTime.Now" }, "forbid": true },
                { "id": "A3", "language": "csharp", "for": "file", "severity": "block", "title": "Small files", "require": { "typesInFile": { "atMost": 1 }, "name": ["A.cs", "B.cs"] } }
            ],
            "structure": {
                "modules": { "web": ["namespace:*.Web"], "app": ["project:App", "folder:src/app"] },
                "directions": { "allow": ["web -> app"], "forbid": ["app->web"], "noCycles": true },
                "references": [{ "from": "web" }],
                "layout": []
            }
        }
        """;

    /// <summary>
    /// The checked-in settings schema matches what the generator produces from the current catalog.
    /// </summary>
    [Fact]
    public void TheSchemaFileIsTheOneTheCatalogGives()
    {
        var generated = SettingsSchemaGenerator.Generate("csharp", new CSharpArtifactCatalog());
        var path = Path.Combine(RepositoryFolder(), "schema", "commitfence.schema.json");

        if(string.CompareOrdinal(Environment.GetEnvironmentVariable(WriteVariable), "1") == 0)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, generated);
        }

        var current = File.Exists(path) ? File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal) : string.Empty;

        Assert.True(string.CompareOrdinal(current, generated) == 0, $"schema/commitfence.schema.json does not match the catalog: run the tests with {WriteVariable}=1 to write the file again.");
    }

    /// <summary>
    /// Every settings sample accepted by the reader is also accepted by the generated JSON schema.
    /// </summary>
    [Fact]
    public void FilesTheReaderAcceptsPassTheSchema()
    {
        var schema = LoadSchema();
        var accepted = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["this repository"] = File.ReadAllText(Path.Combine(RepositoryFolder(), "commitfence.json")),
            ["the file setup writes"] = SetupService.StarterSettings,
            ["every kind of condition"] = AllFeatures,
            ["the same words spelled with escapes"] = /*lang=json,strict*/ """{ "rules": [ { "id": "A", "language": "c\u0073harp", "for": "m\u0065thod", "severity": "bl\u006fck", "title": "T", "forbid": true } ] }"""
        };

        foreach(var entry in accepted)
        {
            RulesFixture.Parse(entry.Value);

            Assert.True(schema.IsValid(entry.Value), $"The schema refuses {entry.Key}, which the reader accepts.");
        }
    }

    /// <summary>
    /// Every invalid settings sample refused by the reader is also rejected by the generated JSON schema.
    /// </summary>
    [Fact]
    public void FilesTheReaderRefusesFailTheSchema()
    {
        var schema = LoadSchema();
        var refused = new string[]
        {
            /*lang=json,strict*/
                                 """{ "rule": [] }""",
            /*lang=json,strict*/
                                 """{ "rules": [ { "id": "A", "language": "csharp", "for": "method", "severity": "block", "title": "T", "forbid": true, "color": "red" } ] }""",
            Rule(/*lang=json,strict*/ """{ "for": "tree", "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "for": "if-statement", "where": { "parameterCount": 1 }, "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "where": { "lines": "40" }, "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "where": { "name": { "atMost": 3 } }, "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "where": { "isOverride": { "not": true } }, "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "where": { "lines": { "matches": "4*" } }, "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "where": { "lines": { "atLeast": 1, "not": 2 } }, "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "where": { "lines": { "below": 4 } }, "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "where": { "declaredAccess": "open" }, "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "where": { "lines": 4.5 }, "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "where": {}, "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "where": { "lines": [] }, "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "require": { "lines": 4 }, "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "forbid": null }"""),
            Rule(/*lang=json,strict*/ """{ "forbid": false }"""),
            Rule(/*lang=json,strict*/ """{ "severity": "error", "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "id": " ", "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "title": null, "forbid": true }"""),
            /*lang=json,strict*/
                                 """{ "extends": "../team/commitfence.json", "rules": [] }""",
            /*lang=json,strict*/
                                 """{ "extends": [""], "rules": [] }""",
            /*lang=json,strict*/
                                 """{ "extends": [1], "rules": [] }""",
            /*lang=json,strict*/
                                 """{ "rules": [ { "id": "S1" } ] }""",
            /*lang=json,strict*/
                                 """{ "rules": [ { "id": "S1", "enabled": "no" } ] }""",
            /*lang=json,strict*/
                                 """{ "rules": [ { "id": "S1", "enabled": false, "title": "Other words" } ] }""",
            /*lang=json,strict*/
                                 """{ "requires": "v1", "rules": [] }""",
            /*lang=json,strict*/
                                 """{ "requires": "1.2.3.4.5", "rules": [] }""",
            /*lang=json,strict*/
                                 """{ "strictness": "loud", "rules": [] }""",
            /*lang=json,strict*/
                                 """{ "strictness": { "error": "block", "warning": "warn" }, "rules": [] }""",
            /*lang=json,strict*/
                                 """{ "rules": [], "structure": { "modules": { "web": ["assembly:Core"] } } }""",
            /*lang=json,strict*/
                                 """{ "rules": [], "structure": { "modules": { "web": [] }, "directions": { "allow": ["web => web"] } } }""",
            /*lang=json,strict*/
                                 """{ "rules": [], "structure": { "modules": {}, "layout": [1] } }""",
            /*lang=json,strict*/
                                 """{ "rules": [], "structure": { "modules": {}, "references": [ { "from": null } ] } }""",
            /*lang=json,strict*/
                                 """{ "rules": [], "structure": { "modules": {}, "layout": [ { "of": [ { "deep": null } ] } ] } }""",
            /*lang=json,strict*/
                                 """{ "requires": "1.0.0.6\n", "rules": [] }""",
            /*lang=json,strict*/
                                 """{ "rules": [], "structure": { "modules": { "web": ["namespace:W"], "app": ["namespace:A"] }, "directions": { "allow": ["web->->app"] } } }""",
            /*lang=json,strict*/
                                 """{ "rules": [], "structure": { "modules": { "web": ["namespace:W"], "app": ["namespace:A"] }, "directions": { "forbid": ["web -> web"] } } }""",
            Rule(/*lang=json,strict*/ """{ "where": { "lines": 9223372036854775808 }, "forbid": true }"""),
            Rule(/*lang=json,strict*/ """{ "where": { "lines": { "atMost": -9223372036854775809 } }, "forbid": true }""")
        };

        foreach(var text in refused)
        {
            var thrown = (SettingsException)null;

            try
            {
                RulesFixture.Parse(text);
            }
            catch(SettingsException exception)
            {
                thrown = exception;
            }

            Assert.NotNull(thrown);
            Assert.False(schema.IsValid(text), $"The schema accepts what the reader refuses: {text}");
        }
    }

    /// <summary>
    /// Top-level <c>$schema</c> keys are preserved first in the file and raise <c>requires</c> to 1.0.0.7.
    /// </summary>
    [Fact]
    public void ASchemaKeyIsReadKeptFirstAndAsksForTheVersionThatReadsIt()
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

                var lines = SplitLines(named.SettingsText());

                Assert.Equal($"    \"$schema\": \"{Address}\",", lines[1]);
                Assert.Equal("1.0.0.7", named.Settings().Requires);
                Assert.Equal(Address, named.Settings().Schema);
                Assert.Null(plain.Settings().Schema);
                Assert.Null(plain.Settings().Requires);

                // a save of the structure alone raises the version in the same way, and leaves the rest of the text as it was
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

                        var structuredLines = SplitLines(structured.SettingsText());

                        Assert.Equal($"    \"$schema\": \"{Address}\",", structuredLines[1]);
                        Assert.Equal("    \"requires\": \"1.0.0.7\",", structuredLines[2]);
                        Assert.Equal("    \"rules\": [],", structuredLines[3]);

                        var rangedLines = SplitLines(ranged.SettingsText());

                        Assert.Equal("    \"requires\": \"1.0.0.6\",", rangedLines[1]);
                        Assert.Contains("\"parameterCount\": { \"atLeast\": 1 }", rangedLines[2], StringComparison.Ordinal);
                    }
                }
            }
        }
    }

    private static string Rule(string overrides)
    {
        using(var overridden = JsonDocument.Parse(overrides))
        {
            var rule = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                ["id"] = JsonSerializer.SerializeToElement("A"),
                ["language"] = JsonSerializer.SerializeToElement("csharp"),
                ["for"] = JsonSerializer.SerializeToElement("method"),
                ["severity"] = JsonSerializer.SerializeToElement("block"),
                ["title"] = JsonSerializer.SerializeToElement("T")
            };

            foreach(var property in overridden.RootElement.EnumerateObject())
            {
                rule[property.Name] = property.Value.Clone();
            }

            return "{ \"rules\": [ " + JsonSerializer.Serialize(rule) + " ] }";
        }
    }

    private static MiniSchemaValidator LoadSchema()
    {
        var text = SettingsSchemaGenerator.Generate("csharp", new CSharpArtifactCatalog());

        return new MiniSchemaValidator(JsonElement.Parse(text));
    }

    private static List<string> SplitLines(string text)
    {
        var lines = new List<string>();
        var remaining = text.AsSpan();

        while(true)
        {
            var index = remaining.IndexOf('\n');

            if(index < 0)
            {
                lines.Add(remaining.ToString());
                return lines;
            }

            lines.Add(remaining.Slice(0, index).ToString());
            remaining = remaining.Slice(index + 1);
        }
    }

    private static string RepositoryFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);

        while(folder != null && !File.Exists(Path.Combine(folder.FullName, "CF.slnx")))
        {
            folder = folder.Parent;
        }

        if(folder == null)
            throw new InvalidOperationException("The repository's folder was not found above the tests.");

        return folder.FullName;
    }
}