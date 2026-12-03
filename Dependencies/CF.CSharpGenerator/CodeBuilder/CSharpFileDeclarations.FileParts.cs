#region Usings
using System;
using System.Collections.Generic;
#endregion

namespace CF.CodeGeneration;

/// <summary>
/// The doc comments of the declarations, the generated-file header and the usings.
/// </summary>
public static partial class CSharpFileDeclarations
{
    extension(CSharpFile)
    {
        #region Doc Comments
        /// <summary>
        /// Writes the documentation comment of a property: its summary, then what it holds as a value tag. Nothing is
        /// written when the property has no summary.
        /// </summary>
        /// <param name="prop">The property to document.</param>
        public static void PropXmlComment(PropertyDeclaration prop)
        {
            if(prop.Summary == null || prop.Summary.Count == 0)
                return;

            XmlSummaryLines(prop.Summary);

            //a property documents its value; <returns> is for methods
            CSharpFile.LineNoEnding("/// <value>");
            CSharpFile.AppendIndented("/// ");
            AppendTypeDescription(prop);
            CSharpFile.LineNoEnding("/// </value>");
        }

        /// <summary>
        /// Writes the documentation comment of a field: its summary. Nothing is written when the field has no summary.
        /// </summary>
        /// <param name="field">The field to document.</param>
        public static void FieldXmlComment(FieldDeclaration field)
        {
            if(field.Summary == null || field.Summary.Count == 0)
                return;

            XmlSummaryLines(field.Summary);
        }

        /// <summary>
        /// Writes the documentation comment of a method: its summary, a param tag for each parameter and, when the
        /// method returns a value, a returns tag. A method that returns void, or a Task without a value, has no returns
        /// tag. Nothing is written when the method has no summary.
        /// </summary>
        /// <param name="method">The method to document.</param>
        public static void MethodXmlComment(MethodDeclaration method)
        {
            if(method.Summary == null || method.Summary.Count == 0)
                return;

            XmlSummaryLines(method.Summary);
            XmlParams(method.Parameters);

            //only a method that returns a value gets the <returns> comment
            if(!ReturnsValue(method))
                return;

            CSharpFile.LineNoEnding("/// <returns>");
            CSharpFile.AppendIndented("/// ");
            AppendTypeDescription(method);
            CSharpFile.LineNoEnding("/// </returns>");
        }

        /// <summary>
        /// Writes the documentation comment of a constructor: its summary and a param tag for each parameter. Nothing
        /// is written when the constructor has no summary.
        /// </summary>
        /// <param name="method">The constructor to document.</param>
        public static void ConstructorXmlComment(ConstructorDeclaration method)
        {
            if(method.Summary == null || method.Summary.Count == 0)
                return;

            XmlSummaryLines(method.Summary);
            XmlParams(method.Parameters);
        }
        #endregion

        #region Header
        /// <summary>
        /// Writes the comment at the top of a generated file: the token, a banner that says the file was generated, and
        /// for a partial type how to add code to it in a separate file.
        /// </summary>
        /// <param name="type">The type the file declares; a partial one adds the example of its other part.</param>
        /// <param name="token">The text of the first line, above the banner.</param>
        public static void Header(IDeclaration type, string token)
        {
            var typeKind = type.Artifact.ToString();

            HeaderStart(typeKind, token);

            if(type.IsPartial)
            {
                CSharpFile.Append("To add your own code create a partial ");
                CSharpFile.Append(typeKind);
                CSharpFile.Append(" in");
                CSharpFile.EmptyLine();
                CSharpFile.Append("a separate file with the following declaration:");
                CSharpFile.EmptyLine();
                TypeDeclarationExample(type);
            }

            HeaderEnd();
        }

        /// <summary>
        /// Writes the comment at the top of a generated file: the token and a banner that says the file was generated.
        /// </summary>
        /// <param name="type">The kind of declaration the file holds, named in the banner.</param>
        /// <param name="token">The text of the first line, above the banner.</param>
        public static void Header(ArtifactKind type, string token)
        {
            HeaderStart(type.ToString(), token);
            HeaderEnd();
        }
        #endregion

        #region Usings
        /// <summary>
        /// Writes the using directives of a file, once for each namespace and alias, and an empty line after them.
        /// Nothing is written when there are none.
        /// </summary>
        /// <param name="usings">The namespaces to use; null or empty for none.</param>
        public static void UsingStatements(List<UsingNamespace> usings)
        {
            if(usings == null || usings.Count < 1)
                return;

            var alreadyAdded = new HashSet<string>(usings.Count, StringComparer.Ordinal);

            foreach(var ns in usings)
            {
                var usingId = $"{ns.Name}-{ns.Alias}";

                if(alreadyAdded.Contains(usingId))
                    continue;

                alreadyAdded.Add(usingId);

                if(!ns.AliasRequired)
                {
                    CSharpFile.UsingNamespace(ns.Name);
                }
                else
                {
                    //the alias comment goes on the same line, right after the ';'
                    CSharpFile.Append("using ");
                    CSharpFile.Append(ns.Alias);
                    CSharpFile.Append(" = ");
                    CSharpFile.Append(ns.Name);
                    CSharpFile.Append(';');
                    CSharpFile.Append(ns.AliasComment);
                    CSharpFile.EmptyLine();
                }
            }

            CSharpFile.EmptyLine();
        }
        #endregion
    }

    private static bool ReturnsValue(MethodDeclaration method)
    {
        return !method.ReturnType.IsVoid && !method.ReturnType.IsTask;
    }

    private static void HeaderStart(string typeKind, string token)
    {
        CSharpFile.Append(token);
        CSharpFile.EmptyLine();
        CSharpFile.Append("/************************************************");
        CSharpFile.EmptyLine();
        CSharpFile.Append("This ");
        CSharpFile.Append(typeKind);
        CSharpFile.Append(" has been generated dynamically.");
        CSharpFile.EmptyLine();
        CSharpFile.Append("Any changes you make here will be overwritten.");
        CSharpFile.EmptyLine();
    }

    private static void HeaderEnd()
    {
        CSharpFile.Append("************************************************/");
        CSharpFile.EmptyLine();
        CSharpFile.EmptyLine();
    }

    private static void TypeDeclarationExample(IDeclaration type)
    {
        CSharpFile.EmptyLine();
        CSharpFile.OpenNamespace(type.Namespace);
        CSharpFile.AppendIndented(_accessModifiers[type.AccessModifier]);

        if(type.IsPartial)
            CSharpFile.Append(" partial");

        CSharpFile.Append(' ');
        CSharpFile.Append(DescribeKeyword(type.Artifact));
        CSharpFile.Append(' ');
        CSharpFile.Append(type.Name);

        //a generic type's other part needs its type parameters, or it declares another type
        if(type is IGenericDeclaration genericType)
            ComposeGenericParams(genericType);

        CSharpFile.EmptyLine();
        CSharpFile.OpenBlock();
        CSharpFile.CloseBlock();
        CSharpFile.CloseNamespace();
        CSharpFile.EmptyLine();
    }

    private static string DescribeKeyword(ArtifactKind kind)
    {
        switch(kind)
        {
            case ArtifactKind.Class:
                return "class";
            case ArtifactKind.Interface:
                return "interface";
            case ArtifactKind.Enum:
                return "enum";
            case ArtifactKind.Struct:
                return "struct";
            default:
                return kind.ToString().ToLowerInvariant();
        }
    }
}