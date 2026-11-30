using System;
using System.Collections.Generic;
using System.Text;
using CF.Core.Texts;

namespace CF.Tests.Review.Support;

/// <summary>
/// The rules and the C# that the review tests read: a small class a rule can be broken in, and the files of a project.
/// </summary>
internal static class ReviewSources
{
    public static string Team010 { get; } = /*lang=json,strict*/ """
        {
            "id": "TEAM010",
            "language": "csharp",
            "for": "if-statement",
            "severity": "block",
            "title": "No braces around a single-line if",
            "where": { "statementsInBody": 1, "bodyFitsOnOneLine": true },
            "require": { "braces": false }
        }
        """;

    public static string Team011 { get; } = /*lang=json,strict*/ """
        {
            "id": "TEAM011",
            "language": "csharp",
            "for": "method",
            "severity": "block",
            "title": "Only public and private methods inside an internal class",
            "where": { "containingType": "class", "containingTypeDeclaredAccess": "internal" },
            "require": { "declaredAccess": ["public", "private"] }
        }
        """;

    public static string Team011Written { get; } = /*lang=json,strict*/ """
        {
            "id": "TEAM011S",
            "language": "csharp",
            "for": "method",
            "severity": "block",
            "title": "Only public and private methods inside a class written internal",
            "where": { "containingType": "class", "containingTypeWrittenAccess": "internal" },
            "require": { "writtenAccess": ["public", "private"] }
        }
        """;

    public static string Documented { get; } = /*lang=json,strict*/ """
        {
            "id": "DOC1",
            "language": "csharp",
            "for": "method",
            "severity": "block",
            "title": "A method has documentation",
            "require": { "documentationPresent": true }
        }
        """;

    public static string NoRun { get; } = /*lang=json,strict*/ """
        {
            "id": "EXT010",
            "language": "csharp",
            "for": "method",
            "severity": "block",
            "title": "No method named Run",
            "where": { "name": "Run" },
            "forbid": true
        }
        """;

    public static string NoSystemTuple { get; } = /*lang=json,strict*/ """
        {
            "id": "CR17-3",
            "language": "csharp",
            "for": "usage",
            "severity": "block",
            "title": "Rule 17: no System.Tuple",
            "where": { "targetType": { "matches": "System.Tuple*" } },
            "forbid": true
        }
        """;

    public static string NoDateTimeNow { get; } = /*lang=json,strict*/ """
        {
            "id": "TEAM012",
            "language": "csharp",
            "for": "usage",
            "severity": "block",
            "title": "Use IClock, not DateTime.Now",
            "where": { "target": "System.DateTime.Now" },
            "forbid": true
        }
        """;

    public static string FieldNeededAsConstant { get; } = /*lang=json,strict*/ """
        {
            "id": "CR19-1",
            "language": "csharp",
            "for": "field",
            "severity": "block",
            "title": "Rule 19: a static get-only property instead of const, unless the language needs a constant",
            "where": { "isConst": true, "neededAsConstant": false },
            "forbid": true
        }
        """;

    public static string SwitchOnEnumsAndIntegers { get; } = /*lang=json,strict*/ """
        {
            "id": "CR16-2",
            "language": "csharp",
            "for": "switch-statement",
            "severity": "block",
            "title": "Rule 16: switch only on enums and integers",
            "require": { "governingKind": ["enum", "integer"] }
        }
        """;

    /// <summary>
    /// What a review of a whole folder says it left out, because it makes no build.
    /// </summary>
    public static string FolderReviewLeftOut { get; } = "This review made no build: it left out the .editorconfig diagnostics, the compiler's errors and warnings, the rules that read a project's build settings, and the structure rules.";

    /// <summary>
    /// What a review of a change (the staged changes, a range of commits) says it left out, because it makes no build.
    /// </summary>
    public static string ChangeReviewLeftOut { get; } = "This review made no build: it left out the .editorconfig diagnostics, the compiler's errors and warnings, the rules that read a project's build settings, the structure rules, and whether a const field is needed as a constant.";

    public static string ProjectFile { get; } = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net11.0</TargetFramework>
            <EnableNETAnalyzers>false</EnableNETAnalyzers>
          </PropertyGroup>
        </Project>
        """;

    public static string SignBad { get; } = """
        public int Sign(int x)
        {
            if(x > 0)
            {
                return 1;
            }

            return 0;
        }
        """;

    public static string SignOk { get; } = """
        public int Sign(int x)
        {
            if(x > 0)
                return 1;

            return 0;
        }
        """;

    public static string Add { get; } = """
        public int Add(int a, int b)
        {
            return a + b;
        }
        """;

    public static string Twice { get; } = """
        public int Twice(int a)
        {
            return a * 2;
        }
        """;

    /// <summary>
    /// A settings file with these rules (each one a piece of JSON).
    /// </summary>
    public static string Settings(params string[] rules)
    {
        return "{ \"rules\": [" + string.Join(",", rules) + "] }" + "\n";
    }

    /// <summary>
    /// A public class in the namespace Demo with the methods, each one indented as a member.
    /// </summary>
    public static string Class(string name, params string[] methods)
    {
        return ClassWith("public class " + name, methods);
    }

    public static string ClassWith(string header, params string[] methods)
    {
        var text = new StringBuilder();

        text.Append("namespace Demo;\n\n").Append(header).Append("\n{\n");
        for(var i = 0; i < methods.Length; i++)
        {
            if(i > 0)
                text.Append('\n');

            foreach(var line in TextPieces.LinesOf(methods[i]))
            {
                if(line.Length == 0)
                {
                    text.Append('\n');
                }
                else
                {
                    text.Append("    ").Append(line).Append('\n');
                }
            }
        }

        return text.Append("}\n").ToString();
    }

    /// <summary>
    /// The files of a small project: its project file and the class.
    /// </summary>
    public static Dictionary<string, string> Project(params FileText[] files)
    {
        var all = new Dictionary<string, string>(StringComparer.Ordinal) { ["Demo.csproj"] = ProjectFile + "\n" };

        foreach(var file in files)
        {
            all[file.Path] = file.Text;
        }

        return all;
    }

    /// <summary>
    /// The line, counted from 1, of the first line that holds the text.
    /// </summary>
    public static int LineOf(string source, string text)
    {
        var lines = TextPieces.LinesOf(source);

        for(var i = 0; i < lines.Count; i++)
        {
            if(lines[i].Contains(text, StringComparison.Ordinal))
                return i + 1;
        }

        throw new InvalidOperationException($"'{text}' is not in the source");
    }
}