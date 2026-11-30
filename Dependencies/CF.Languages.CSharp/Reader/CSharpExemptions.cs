using System;
using System.Collections.Generic;
using System.Reflection.Metadata;
using System.Xml;
using System.Xml.Linq;
using CF.Analysis.Reader;
using CF.Core.Code;
using CF.Core.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CF.Languages.CSharp.Reader;

/// <summary>Finds exemptions in C# syntax, compiler suppressions, and XML project or solution comments.</summary>
internal static class CSharpExemptions
{
    private static readonly Lazy<MetadataReference[]> _references = new Lazy<MetadataReference[]>(CoreLibrary);

    /// <summary>Reads exemptions from a C# source file, XML project/solution file, or legacy solution file.</summary>
    public static IReadOnlyList<SourceExemption> Read(CodeFile file)
    {
        if(ProjectFileReader.IsXmlFile(file.Path))
            return ReadXml(file.Content);

        if(ProjectFileReader.IsSlnFile(file.Path))
            return Array.Empty<SourceExemption>();

        return Read(file.Content);
    }

    /// <summary>Reads exemptions from C# source text.</summary>
    public static IReadOnlyList<SourceExemption> Read(string content)
    {
        var result = new List<SourceExemption>();

        ReadSyntax(content, 0, result);
        StableSort.Sort(result, CompareByPosition);
        return result;
    }

    private static IReadOnlyList<SourceExemption> ReadXml(string content)
    {
        XDocument document;

        try
        {
            document = XDocument.Parse(content, LoadOptions.SetLineInfo | LoadOptions.PreserveWhitespace);
        }
        catch(XmlException)
        {
            return Array.Empty<SourceExemption>();
        }

        var lines = SourceText.From(content).Lines;
        var result = new List<SourceExemption>();

        foreach(var node in document.DescendantNodes())
        {
            var comment = node as XComment;

            if(comment == null)
                continue;

            AddXmlAllow(result, comment, lines);
        }

        StableSort.Sort(result, CompareByPosition);
        return result;
    }

    private static int CompareByPosition(SourceExemption left, SourceExemption right)
    {
        var byLine = left.Line.CompareTo(right.Line);

        if(byLine != 0)
            return byLine;

        return left.Column.CompareTo(right.Column);
    }

    private static void AddXmlAllow(List<SourceExemption> result, XComment comment, TextLineCollection lines)
    {
        if(comment.Value.Contains('\n', StringComparison.Ordinal) || comment.Value.Contains('\r', StringComparison.Ordinal))
            return;

        var info = comment as IXmlLineInfo;

        if(info == null || !info.HasLineInfo())
            return;

        var lineNumber = info.LineNumber;

        if(lineNumber < 1 || lineNumber > lines.Count)
            return;

        var column = Math.Max(1, info.LinePosition - 4);
        var lineText = lines[lineNumber - 1].ToString().AsSpan();
        var startIndex = column - 1;

        if(startIndex + 4 > lineText.Length || !lineText.Slice(startIndex, 4).SequenceEqual("<!--".AsSpan()))
            return;

        var endIndex = startIndex + 4 + comment.Value.Length + 3;
        var only = lineText.Slice(0, startIndex).Trim().IsEmpty
            && (endIndex >= lineText.Length || lineText.Slice(endIndex).Trim().IsEmpty);
        var exemption = AllowComment.Read(comment.Value, lineNumber, column, only);

        if(exemption != null)
            result.Add(exemption);
    }

    private static void ReadSyntax(string content, int lineOffset, List<SourceExemption> result)
    {
        var tree = CSharpSyntaxTree.ParseText(content);
        var lines = tree.GetText().Lines;
        var root = tree.GetRoot();

        foreach(var trivia in root.DescendantTrivia())
        {
            var line = lines.GetLineFromPosition(trivia.SpanStart);
            var column = trivia.SpanStart - line.Start + 1;
            var number = line.LineNumber + lineOffset + 1;

            if(trivia.IsKind(SyntaxKind.DisabledTextTrivia))
            {
                ReadSyntax(trivia.ToString(), number - 1, result);
            }
            else if(trivia.GetStructure() is PragmaWarningDirectiveTriviaSyntax pragma && pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword))
            {
                AddPragma(result, pragma, number, column);
            }
            else if(IsSingleLineComment(trivia, line))
            {
                var exemption = ReadAllow(trivia, line, number, column);

                if(exemption != null)
                    result.Add(exemption);
            }
        }

        var semanticModel = new ExemptionSemanticModel(tree, _references.Value);

        foreach(var node in root.DescendantNodes())
        {
            var attribute = node as AttributeSyntax;

            if(attribute == null)
                continue;

            var position = lines.GetLinePosition(attribute.SpanStart);
            var exemption = ReadAttribute(attribute, semanticModel, position.Line + lineOffset + 1, position.Character + 1);

            if(exemption != null)
                result.Add(exemption);
        }
    }

    private static unsafe MetadataReference[] CoreLibrary()
    {
        // The runtime owns this metadata for the lifetime of the process, including in the single-file app.
        if(!typeof(string).Assembly.TryGetRawMetadata(out var blob, out var length))
            return Array.Empty<MetadataReference>();

        var module = ModuleMetadata.CreateFromMetadata((IntPtr)blob, length);

        return new MetadataReference[] { AssemblyMetadata.Create(module).GetReference() };
    }

    private static bool IsSingleLineComment(SyntaxTrivia trivia, TextLine line)
    {
        return trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
            || (trivia.IsKind(SyntaxKind.MultiLineCommentTrivia) && trivia.Span.End <= line.End);
    }

    private static SourceExemption ReadAllow(SyntaxTrivia trivia, TextLine line, int number, int column)
    {
        var comment = trivia.ToString();
        var block = trivia.IsKind(SyntaxKind.MultiLineCommentTrivia);

        if(block && (comment.Length < 4 || !comment.EndsWith("*/", StringComparison.Ordinal)))
            return null;

        var text = line.ToString().AsSpan();
        var only = text.Slice(0, column - 1).Trim().IsEmpty && text.Slice(trivia.Span.End - line.Start).Trim().IsEmpty;
        var commentSpan = comment.AsSpan();
        var body = block ? commentSpan.Slice(2, commentSpan.Length - 4).ToString() : commentSpan.Slice(2).ToString();

        return AllowComment.Read(body, number, column, only);
    }

    private static void AddPragma(List<SourceExemption> result, PragmaWarningDirectiveTriviaSyntax pragma, int line, int column)
    {
        var comment = FindSingleLineComment(pragma);
        var reason = comment.RawKind == 0 ? null : NonBlank(comment.ToString().AsSpan(2));

        if(pragma.ErrorCodes.Count == 0)
            result.Add(new SourceExemption(line, column) { Form = ExemptionForm.Pragma, Reason = reason });

        foreach(var code in pragma.ErrorCodes)
        {
            if(!code.IsMissing)
                result.Add(new SourceExemption(line, column) { RuleId = code.ToString(), Form = ExemptionForm.Pragma, Reason = reason });
        }
    }

    private static SyntaxTrivia FindSingleLineComment(PragmaWarningDirectiveTriviaSyntax pragma)
    {
        foreach(var trivia in pragma.DescendantTrivia())
        {
            if(trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
                return trivia;
        }

        return default;
    }

    private static SourceExemption ReadAttribute(AttributeSyntax attribute, ExemptionSemanticModel semanticModel, int line, int column)
    {
        var name = attribute.Name.GetLastToken().ValueText;

        if(string.CompareOrdinal(name, "SuppressMessage") != 0 && string.CompareOrdinal(name, "SuppressMessageAttribute") != 0)
            return null;

        var arguments = attribute.ArgumentList != null ? attribute.ArgumentList.Arguments : default;
        var checkId = FindColonArgument(arguments, "checkId");

        if(checkId == null && arguments.Count > 1 && arguments[1].NameEquals == null && arguments[1].NameColon == null)
            checkId = arguments[1];

        var id = StringValue(checkId);

        if(id == null)
            id = ConstantId(checkId, semanticModel);

        var rule = id;

        if(id != null)
        {
            var colon = id.AsSpan().IndexOf(':');

            if(colon >= 0)
                rule = NonBlank(id.AsSpan(0, colon));
        }

        var reason = StringValue(FindEqualsArgument(arguments, "Justification"));

        if(rule == null)
            rule = "(not a literal)";

        return new SourceExemption(line, column) { RuleId = rule, Form = ExemptionForm.SuppressMessage, Reason = reason };
    }

    private static AttributeArgumentSyntax FindColonArgument(SeparatedSyntaxList<AttributeArgumentSyntax> arguments, string name)
    {
        foreach(var argument in arguments)
        {
            if(argument.NameColon != null && string.CompareOrdinal(argument.NameColon.Name.Identifier.ValueText, name) == 0)
                return argument;
        }

        return null;
    }

    private static AttributeArgumentSyntax FindEqualsArgument(SeparatedSyntaxList<AttributeArgumentSyntax> arguments, string name)
    {
        foreach(var argument in arguments)
        {
            if(argument.NameEquals != null && string.CompareOrdinal(argument.NameEquals.Name.Identifier.ValueText, name) == 0)
                return argument;
        }

        return null;
    }

    /// <summary>
    /// The text of a constant string expression: a concatenation of literals, a constant or <c>nameof</c>. Only this file
    /// is known, so a constant declared in another file gives nothing: it needs the project.
    /// </summary>
    private static string ConstantId(AttributeArgumentSyntax argument, ExemptionSemanticModel semanticModel)
    {
        if(argument == null)
            return null;

        var constant = semanticModel.Get().GetConstantValue(argument.Expression);

        if(constant.HasValue && constant.Value is string text)
            return NonBlank(text);

        return null;
    }

    private static string StringValue(AttributeArgumentSyntax argument)
    {
        if(argument != null && argument.Expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression))
            return NonBlank(literal.Token.ValueText);

        return null;
    }

    private static string NonBlank(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string NonBlank(ReadOnlySpan<char> value)
    {
        var trimmed = value.Trim();

        return trimmed.IsEmpty ? null : trimmed.ToString();
    }
}