using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using System.Xml.Linq;
using CF.Analysis.Catalog;
using CF.Analysis.Catalog.Types;
using CF.Core.Code;
using Microsoft.CodeAnalysis.Text;

namespace CF.Analysis.Reader;

/// <summary>
/// Reads C# project (.csproj) and solution (.slnx, .sln) files into whole-file artifacts without running MSBuild.
/// </summary>
public static class ProjectFileReader
{
    /// <summary>Whether the path names a C# project file.</summary>
    /// <param name="path">The file path, judged by its ending alone, whatever its case.</param>
    /// <returns><c>true</c> for a .csproj file; otherwise, <c>false</c>.</returns>
    public static bool IsProjectFile(string path)
    {
        return path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether the path names a legacy text solution file.</summary>
    /// <param name="path">The file path, judged by its ending alone, whatever its case.</param>
    /// <returns><c>true</c> for a .sln file; otherwise, <c>false</c>.</returns>
    public static bool IsSlnFile(string path)
    {
        return path.EndsWith(".sln", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether the path names any solution file.</summary>
    /// <param name="path">The file path, judged by its ending alone, whatever its case.</param>
    /// <returns><c>true</c> for a .slnx or .sln file; otherwise, <c>false</c>.</returns>
    public static bool IsSolutionFile(string path)
    {
        return IsSlnxFile(path) || IsSlnFile(path);
    }

    /// <summary>Whether the path names an XML project or solution file.</summary>
    /// <param name="path">The file path, judged by its ending alone, whatever its case.</param>
    /// <returns><c>true</c> for a .csproj or .slnx file; otherwise, <c>false</c>.</returns>
    public static bool IsXmlFile(string path)
    {
        return IsProjectFile(path) || IsSlnxFile(path);
    }

    /// <summary>Reads a .csproj file into a single whole-file project artifact.</summary>
    /// <param name="file">The file, with its path and its text.</param>
    /// <returns>The project artifact, alone in its list.</returns>
    /// <exception cref="CodeReadException">The file is not well-formed XML.</exception>
    public static IReadOnlyList<Artifact> ReadProject(CodeFile file)
    {
        var document = ParseXml(file.Content);
        var root = document.Root;
        var sdk = ReadSdkAttribute(root);
        var span = WholeFileSpan(file.Content, root);
        var reach = new ArtifactReach(span, Array.Empty<SourceSpan>(), null) { IsWholeFile = true };
        var properties = new PropertyList()
            .Syntax(CSharpNames.Name, Path.GetFileName(file.Path))
            .Syntax(ProjectType.Sdk, sdk)
            .ToList();

        return new List<Artifact> { new Artifact
        {
            Type = ProjectType.Name,
            Language = file.Language,
            File = file.Path,
            Span = span,
            Properties = properties,
            Reach = reach
        } };
    }

    /// <summary>Reads a .slnx or .sln file into a single whole-file solution artifact.</summary>
    /// <param name="file">The file, with its path and its text.</param>
    /// <returns>The solution artifact, alone in its list.</returns>
    /// <exception cref="CodeReadException">The .slnx file is not well-formed XML.</exception>
    public static IReadOnlyList<Artifact> ReadSolution(CodeFile file)
    {
        var isSlnx = IsSlnxFile(file.Path);
        var root = (XElement)null;

        if(isSlnx)
            root = ParseXml(file.Content).Root;

        var span = WholeFileSpan(file.Content, root);
        var reach = new ArtifactReach(span, Array.Empty<SourceSpan>(), null) { IsWholeFile = true };
        var properties = new PropertyList()
            .Syntax(SolutionType.Format, isSlnx ? "slnx" : "sln")
            .ToList();

        return new List<Artifact> { new Artifact
        {
            Type = SolutionType.Name,
            Language = file.Language,
            File = file.Path,
            Span = span,
            Properties = properties,
            Reach = reach
        } };
    }

    private static bool IsSlnxFile(string path)
    {
        return path.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadSdkAttribute(XElement root)
    {
        if(root == null || string.CompareOrdinal(root.Name.LocalName, "Project") != 0)
            return string.Empty;

        var attribute = root.Attribute("Sdk");

        if(attribute == null || attribute.Value == null)
            return string.Empty;

        return attribute.Value;
    }

    private static XDocument ParseXml(string content)
    {
        try
        {
            return XDocument.Parse(content, LoadOptions.SetLineInfo | LoadOptions.PreserveWhitespace);
        }
        catch(XmlException exception)
        {
            var line = exception.LineNumber > 0 ? exception.LineNumber : (int?)null;
            var column = exception.LinePosition > 0 ? exception.LinePosition : (int?)null;

            throw new CodeReadException(exception.Message, line, column);
        }
    }

    private static SourceSpan WholeFileSpan(string content, XElement root)
    {
        var startLine = 1;
        var startColumn = 1;

        if(root is IXmlLineInfo info && info.HasLineInfo())
        {
            startLine = Math.Max(1, info.LineNumber);
            startColumn = Math.Max(1, info.LinePosition - 1);
        }

        var lines = SourceText.From(content).Lines;
        var endLine = Math.Max(startLine, lines.Count);
        var lastLine = lines[lines.Count - 1];
        var endColumn = lastLine.End - lastLine.Start + 1;

        if(endLine == startLine && endColumn < startColumn)
            endColumn = startColumn;

        return new SourceSpan(startLine, startColumn, endLine, endColumn);
    }
}