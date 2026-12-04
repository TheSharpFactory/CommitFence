using System;
using System.Collections.Generic;
using System.IO;
using CF.Adapters.Machine;
using CF.Adapters.Storage;
using CF.Core.Code;
using CF.Core.Review;
using CF.Core.Rules;
using CF.Core.Services;
using CF.Languages.CSharp;
using CF.Languages.CSharp.Reader;
using CF.Tests.Rules.Support;
using CF.Tests.Toolchain.Support;
using Xunit;

namespace CF.Tests.Rules;

/// <summary>Checks class folder and baseTypes, and file lines and hasTypeNamedLikeFile.</summary>
public sealed class ClassAndFilePropertiesTests
{
    /// <summary>
    /// Class folder paths always start with a forward slash and use forward-slash separators.
    /// </summary>
    /// <param name="path">The repository-relative file path.</param>
    /// <param name="expected">The expected <c>folder</c> property value.</param>
    [Theory]
    [InlineData("Order.cs", "/")]
    [InlineData("JsonContexts/OrderContext.cs", "/JsonContexts")]
    [InlineData("App/JsonContexts/OrderContext.cs", "/App/JsonContexts")]
    [InlineData("App\\JsonContexts\\OrderContext.cs", "/App/JsonContexts")]
    public void ReadsClassFolderWithLeadingForwardSlash(string path, string expected)
    {
        var artifact = ReadSingle("class", path, "public class OrderContext {}");

        Assert.Equal(expected, ReadProperty(artifact, "folder").Text);
    }

    /// <summary>
    /// Class <c>baseTypes</c> reads the base-list types exactly as written in source.
    /// </summary>
    /// <param name="source">The C# class declaration to inspect.</param>
    /// <param name="expected">The expected <c>baseTypes</c> text.</param>
    [Theory]
    [InlineData("public class OrderContext : JsonSerializerContext {}", "JsonSerializerContext")]
    [InlineData("public class MainWindow : Window, IDisposable {}", "Window, IDisposable")]
    [InlineData("public class Plain {}", "")]
    public void ReadsClassBaseTypesAsWritten(string source, string expected)
    {
        var artifact = ReadSingle("class", "src/Sample.cs", source);

        Assert.Equal(expected, ReadProperty(artifact, "baseTypes").Text);
    }

    /// <summary>
    /// File <c>lines</c> counts lines across LF, CRLF, trailing newline, and Unicode line separators.
    /// </summary>
    /// <param name="source">The C# source text.</param>
    /// <param name="expected">The expected line count.</param>
    [Theory]
    [InlineData("", 0)]
    [InlineData("class A {}", 1)]
    [InlineData("namespace App;\n\nclass A\n{\n}", 5)]
    [InlineData("namespace App;\n\nclass A\n{\n}\n", 5)]
    [InlineData("namespace App;\r\n\r\nclass A\r\n{\r\n}\r\n", 5)]
    [InlineData("class A {}\u2028class B {}", 2)]
    [InlineData("class A {}\u0085class B {}\u2029", 2)]
    public void ReadsFileLineCount(string source, long expected)
    {
        var artifact = ReadSingle("file", "src/A.cs", source);

        Assert.Equal(expected, ReadProperty(artifact, "lines").Number);
    }

    /// <summary>
    /// File <c>hasTypeNamedLikeFile</c> is true when the single top-level declaration matches the file stem.
    /// </summary>
    /// <param name="path">The file path whose name is compared against top-level types.</param>
    /// <param name="source">The C# source text.</param>
    /// <param name="expected">Whether a matching top-level type is expected.</param>
    [Theory]
    [InlineData("src/Shape.cs", "public interface Shape {}", true)]
    [InlineData("src/Shape.cs", "public interface Shape<T> {}", true)]
    [InlineData("src/Color.cs", "namespace App; public enum Color { Red }", true)]
    [InlineData("src/Point.cs", "namespace App { public record Point(int X, int Y); }", true)]
    [InlineData("src/Bounds.cs", "public struct Bounds {}", true)]
    [InlineData("src/Handler.cs", "namespace App { namespace Events { public delegate void Handler<T>(T value); } }", true)]
    [InlineData("src/Views/MainWindow.axaml.cs", "namespace App.Views; public partial class MainWindow {}", true)]
    [InlineData("src/TwoTypes.cs", "public class First {} public class Second {}", false)]
    [InlineData("src/Outer.cs", "public class Other { public class Outer {} }", false)]
    [InlineData("src/AssemblyInfo.cs", "[assembly: System.CLSCompliant(false)]", false)]
    public void ChecksWhetherATopLevelTypeMatchesTheFileName(string path, string source, bool expected)
    {
        var artifact = ReadSingle("file", path, source);

        Assert.Equal(expected, ReadProperty(artifact, "hasTypeNamedLikeFile").Flag);
    }

    /// <summary>
    /// Trying a path-dependent rule refuses pasted code without a file name and succeeds when a file path is given.
    /// </summary>
    /// <param name="artifactType">The target artifact type.</param>
    /// <param name="conditions">The JSON <c>where</c>/<c>require</c> clauses.</param>
    /// <param name="source">The C# source snippet.</param>
    /// <param name="filePath">The file path used when trying against a file.</param>
    [Theory]
    [InlineData("class", """ "where":{"baseTypes":{"matches":"*JsonSerializerContext*"}},"require":{"folder":{"matches":"*/JsonContexts"}} """, "public class OrderContext : JsonSerializerContext {}", "App/JsonContexts/OrderContext.cs")]
    [InlineData("file", """ "where":{"typesInFile":{"atLeast":1}},"require":{"hasTypeNamedLikeFile":true} """, "public interface Shape {}", "src/Shape.cs")]
    public void TryRuleOnPastedCodeReportsThatFileNameIsNeeded(string artifactType, string conditions, string source, string filePath)
    {
        var refusal = "This rule reads the file's name, so it cannot be tried on pasted code. Try it on a file with commitfence rules try CHECK <file>.";

        using(var fixture = new RulesFixture($$"""{"rules":[{"id":"CHECK","language":"csharp","for":"{{artifactType}}","severity":"block","title":"Path check",{{conditions}}}]}"""))
        {
            var data = fixture.Commands.DataFolder;
            var files = new SystemFileSystem();
            var languages = new List<ILanguage> { new CSharpLanguage(new FakeDotnet(), files) };
            var service = new RuleService(files, new FileSettingsLock(data), languages, new ICodeAnalysis[] { new CSharpCodeAnalysis() });

            fixture.Write(filePath, source);

            var fromPaste = service.TryRuleOnCode(fixture.SettingsPath, "CHECK", source);
            var fromFile = service.TryRuleOnFile(fixture.SettingsPath, "CHECK", Path.Combine(fixture.Folder, filePath), fixture.Folder);

            Assert.Equal(TryStatus.NeedsFileName, fromPaste.Status);
            Assert.Empty(fromPaste.Verdicts);
            Assert.Equal(refusal, fromPaste.Reason);
            Assert.Equal(TryStatus.Tried, fromFile.Status);
            Assert.Equal(TryOutcome.FollowsIt, Assert.Single(fromFile.Verdicts).Outcome);
        }
    }

    /// <summary>
    /// Adding a rule that uses the new class or file properties raises <c>requires</c> to 1.0.0.8.
    /// </summary>
    /// <param name="artifactType">The target artifact type.</param>
    /// <param name="condition">The requirement condition passed to <c>--require</c>.</param>
    [Theory]
    [InlineData("class", "folder~*/JsonContexts")]
    [InlineData("class", "baseTypes~*JsonSerializerContext*")]
    [InlineData("file", "lines<=1500")]
    [InlineData("file", "hasTypeNamedLikeFile=true")]
    public void AddingARuleWithNewPropertiesRaisesRequiresToCoverageVersion(string artifactType, string condition)
    {
        using(var fixture = new RulesFixture(/*lang=json,strict*/ """{"rules":[]}"""))
        {
            var added = fixture.Commands.Run("rules", "add", "R", "--for", artifactType, "--title", "Rule", "--require", condition);

            Assert.Equal(ExitCode.Passed, added.ExitCode);
            Assert.Equal("1.0.0.8", fixture.Settings().Requires);
        }
    }

    private static PropertyValue ReadProperty(Artifact artifact, string name)
    {
        var found = artifact.FindProperty(name);

        Assert.NotNull(found);
        return found.Value;
    }

    private static Artifact ReadSingle(string artifactType, string path, string source)
    {
        var artifacts = new CSharpCodeReader().Read(new CodeFile(path, "csharp", source));
        var match = (Artifact)null;

        for(var i = 0; i < artifacts.Count; i++)
        {
            if(string.Equals(artifacts[i].Type, artifactType, StringComparison.Ordinal))
            {
                Assert.Null(match);
                match = artifacts[i];
            }
        }

        Assert.NotNull(match);
        return match;
    }
}