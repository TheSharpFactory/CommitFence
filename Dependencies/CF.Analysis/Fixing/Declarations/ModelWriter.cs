using System;
using System.Collections.Generic;
using System.Threading;
using CF.CodeGeneration;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// The one class that calls the writer of the artifact model. The writer is one static buffer, so each call starts a file,
/// writes the declaration and takes the text inside one lock. The writers of the documentation comments are called here too:
/// their lines come back one by one, without the indentation and the empty line the model starts a comment with.
/// </summary>
internal static class ModelWriter
{
    private static readonly Lock _gate = new Lock();

    private static int IndentSize { get; } = 4;

    /// <summary>The text the model writes for a class: its head, as far as the opening brace.</summary>
    /// <param name="declaration">The class.</param>
    public static string Class(ClassDeclaration declaration)
    {
        lock(_gate)
        {
            CSharpFile.Start(IndentSize);
            CSharpFile.OpenClass(declaration);

            return CSharpFile.ToString();
        }
    }

    /// <summary>The text the model writes for a method: its head, with the semicolon of a method that has no body.</summary>
    /// <param name="declaration">The method.</param>
    public static string Method(MethodDeclaration declaration)
    {
        lock(_gate)
        {
            CSharpFile.Start(IndentSize);
            CSharpFile.DeclareMethod(declaration);

            return CSharpFile.ToString();
        }
    }

    /// <summary>The text the model writes for a constructor: its head, with no body.</summary>
    /// <param name="declaration">The constructor.</param>
    public static string Constructor(ConstructorDeclaration declaration)
    {
        lock(_gate)
        {
            CSharpFile.Start(IndentSize);
            CSharpFile.Constructor(declaration);

            return CSharpFile.ToString();
        }
    }

    /// <summary>The text the model writes for a field: the whole declaration, with its semicolon.</summary>
    /// <param name="declaration">The field.</param>
    public static string Field(FieldDeclaration declaration)
    {
        lock(_gate)
        {
            CSharpFile.Start(IndentSize);
            CSharpFile.Field(declaration);

            return CSharpFile.ToString();
        }
    }

    /// <summary>The text the model writes for a property: its head, as far as the opening brace.</summary>
    /// <param name="declaration">The property.</param>
    public static string Property(PropertyDeclaration declaration)
    {
        lock(_gate)
        {
            CSharpFile.Start(IndentSize);
            CSharpFile.OpenProperty(declaration);

            return CSharpFile.ToString();
        }
    }

    /// <summary>The documentation comment the model writes for a class: its summary and an element for each type parameter.</summary>
    /// <param name="declaration">The class, with the summary the comment is to have.</param>
    public static CommentParts ClassComment(ClassDeclaration declaration)
    {
        lock(_gate)
        {
            var parts = new CommentParts();
            var bare = new ClassDeclaration { Name = declaration.Name, Summary = declaration.Summary };

            CSharpFile.Start(IndentSize);
            CSharpFile.OpenClass(bare);

            parts.Top.AddRange(CommentLinesOf(CSharpFile.ToString()));
            AddTypeParams(parts, declaration.GenericParams);

            return parts;
        }
    }

    /// <summary>The documentation comment the model writes for a method: its summary, its type parameters, its parameters and what it returns.</summary>
    /// <param name="declaration">The method, with the summary the comment is to have.</param>
    public static CommentParts MethodComment(MethodDeclaration declaration)
    {
        lock(_gate)
        {
            var parts = new CommentParts();
            var top = MethodLines(BareMethod(declaration));

            parts.Top.AddRange(top);
            AddTypeParams(parts, declaration.GenericParams);

            if(declaration.Parameters != null)
            {
                foreach(var parameter in declaration.Parameters)
                {
                    var single = BareMethod(declaration);

                    single.Parameters = new List<MethodParameter> { parameter };
                    parts.Params.Add(new CommentPart(parameter.Name, After(MethodLines(single), top.Count)));
                }
            }

            var typed = BareMethod(declaration);

            typed.ReturnType = declaration.ReturnType;
            parts.Returns.AddRange(After(MethodLines(typed), top.Count));

            return parts;
        }
    }

    /// <summary>The documentation comment the model writes for a constructor: its summary and its parameters.</summary>
    /// <param name="declaration">The constructor, with the summary the comment is to have.</param>
    public static CommentParts ConstructorComment(ConstructorDeclaration declaration)
    {
        lock(_gate)
        {
            var parts = new CommentParts();
            var top = ConstructorLines(BareConstructor(declaration));

            parts.Top.AddRange(top);

            if(declaration.Parameters != null)
            {
                foreach(var parameter in declaration.Parameters)
                {
                    var single = BareConstructor(declaration);

                    single.Parameters = new List<MethodParameter> { parameter };
                    parts.Params.Add(new CommentPart(parameter.Name, After(ConstructorLines(single), top.Count)));
                }
            }

            return parts;
        }
    }

    /// <summary>The documentation comment the model writes for a field: its summary.</summary>
    /// <param name="declaration">The field, with the summary the comment is to have.</param>
    public static CommentParts FieldComment(FieldDeclaration declaration)
    {
        lock(_gate)
        {
            var parts = new CommentParts();

            CSharpFile.Start(IndentSize);
            CSharpFile.FieldXmlComment(declaration);

            parts.Top.AddRange(CommentLinesOf(CSharpFile.ToString()));

            return parts;
        }
    }

    /// <summary>The documentation comment the model writes for a property: its summary and what it holds.</summary>
    /// <param name="declaration">The property, with the summary the comment is to have.</param>
    public static CommentParts PropertyComment(PropertyDeclaration declaration)
    {
        lock(_gate)
        {
            var parts = new CommentParts();

            CSharpFile.Start(IndentSize);
            CSharpFile.PropXmlComment(declaration);

            parts.Top.AddRange(CommentLinesOf(CSharpFile.ToString()));

            return parts;
        }
    }

    private static MethodDeclaration BareMethod(MethodDeclaration declaration)
    {
        return new MethodDeclaration { Name = declaration.Name, Summary = declaration.Summary, ReturnType = TypeInfo.Void };
    }

    private static ConstructorDeclaration BareConstructor(ConstructorDeclaration declaration)
    {
        return new ConstructorDeclaration { Name = declaration.Name, Summary = declaration.Summary };
    }

    private static List<string> MethodLines(MethodDeclaration declaration)
    {
        CSharpFile.Start(IndentSize);
        CSharpFile.MethodXmlComment(declaration);

        return CommentLinesOf(CSharpFile.ToString());
    }

    private static List<string> ConstructorLines(ConstructorDeclaration declaration)
    {
        CSharpFile.Start(IndentSize);
        CSharpFile.ConstructorXmlComment(declaration);

        return CommentLinesOf(CSharpFile.ToString());
    }

    private static void AddTypeParams(CommentParts parts, GenericParameterList genericParams)
    {
        if(genericParams == null)
            return;

        foreach(var genericParam in genericParams)
        {
            CSharpFile.Start(IndentSize);
            CSharpFile.XmlTypeParam(genericParam.Name, string.Empty);

            parts.TypeParams.Add(new CommentPart(genericParam.Name, CommentLinesOf(CSharpFile.ToString())));
        }
    }

    private static List<string> After(List<string> lines, int count)
    {
        return lines.GetRange(count, lines.Count - count);
    }

    // The lines of a comment the model wrote, each trimmed: the empty line it starts a comment with and the declaration a class
    // goes on with are not part of it.
    private static List<string> CommentLinesOf(string text)
    {
        var lines = new List<string>();
        var rest = text.AsSpan();

        while(rest.Length > 0)
        {
            var end = rest.IndexOfAny('\r', '\n');
            var line = end < 0 ? rest : rest.Slice(0, end);
            var trimmed = line.Trim();

            if(trimmed.Length > 0 && !trimmed.StartsWith(DocumentationMark.Line.AsSpan(), StringComparison.Ordinal))
                break;

            if(trimmed.Length > 0)
                lines.Add(trimmed.ToString());

            if(end < 0)
                break;

            rest = rest.Slice(end + 1);
        }

        return lines;
    }
}