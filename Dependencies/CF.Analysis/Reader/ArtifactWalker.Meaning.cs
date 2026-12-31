using System;
using System.Collections.Generic;
using System.Threading;
using CF.Analysis.Catalog;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Facts;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Reader;

/// <summary>
/// What the walker adds when it is given the semantic model: the meaning properties of the artifacts it makes, and the
/// usage artifacts.
/// </summary>
internal sealed partial class ArtifactWalker
{
    private static string NotApplicable { get; } = "none";

    private readonly SemanticModel _model;
    private readonly UseCollector _collector;
    private readonly bool _joinsConstFields;
    private readonly List<PendingConstField> _constFields = new List<PendingConstField>();

    // the names in the code of the file that a symbol switches off, once they were asked for
    private HashSet<string> _switchedOffNames;

    /// <summary>The const fields whose answer waits until the whole file, or every file of the folder, is read.</summary>
    public IReadOnlyList<PendingConstField> ConstFields
    {
        get { return _constFields; }
    }

    /// <summary>The key of each const field this file names where the language needs a constant.</summary>
    public IReadOnlyCollection<string> NeededConstKeys
    {
        get { return _collector == null ? Array.Empty<string>() : _collector.Constants.NeededKeys; }
    }

    /// <summary>Each const field this file names in the initializer of another const field.</summary>
    public IReadOnlyList<ConstChain> ConstChains
    {
        get { return _collector == null ? Array.Empty<ConstChain>() : _collector.Constants.Chains; }
    }

    /// <summary>
    /// Hands each node to the collectors of uses, in the order of the tree, and then visits it.
    /// </summary>
    /// <param name="node">The node to visit.</param>
    public override void Visit(SyntaxNode node)
    {
        if(_collector != null && node != null && node.Parent != null)
            _collector.Take(node);

        base.Visit(node);
    }

    /// <summary>
    /// Adds the usage artifacts, once the whole tree has been visited: a use is joined from what the syntax and the
    /// operations say of the same place, so it is known only at the end.
    /// </summary>
    public void AddUsages()
    {
        if(_collector == null)
            return;

        foreach(var group in _collector.Uses.Groups())
        {
            var properties = new UsageProperties(group.Target);

            foreach(var spot in group.Spots)
            {
                _artifacts.Add(CreateUsage(properties.Of(spot.Detail), spot));
            }
        }
    }

    /// <summary>The syntax properties with the declared access of a class or a method; as they were when the compiler has no symbol for it.</summary>
    private IReadOnlyList<Property> WithDeclaredAccess(IReadOnlyList<Property> syntax, SyntaxNode node, bool withContainer)
    {
        if(_model == null)
            return syntax;

        var access = DeclarationFactWriter.AccessOf(_model, node, CancellationToken.None);

        if(access == null)
            return syntax;

        var properties = new List<Property>(syntax);

        properties.Add(MeaningText(CSharpNames.DeclaredAccess, access.Access));

        if(withContainer)
            properties.Add(MeaningText(CSharpNames.ContainingTypeDeclaredAccess, access.ContainerAccess));

        return properties;
    }

    /// <summary>The syntax properties with the kind of the expression a switch statement switches on; as they were when that type does not resolve.</summary>
    private IReadOnlyList<Property> WithGoverningKind(IReadOnlyList<Property> syntax, SwitchStatementSyntax node)
    {
        if(_model == null)
            return syntax;

        var kind = SwitchFactWriter.GoverningKind(_model, node, CancellationToken.None);

        if(kind == null)
            return syntax;

        var properties = new List<Property>(syntax);

        properties.Add(MeaningText(SwitchStatementType.GoverningKind, kind));

        return properties;
    }

    /// <summary>
    /// The syntax properties with whether a field is needed as a constant: false at once for a field that is not const; for
    /// a const field, the answer is added once the walk is over, and only where the files that are read prove it.
    /// </summary>
    private IReadOnlyList<Property> WithNeededAsConstant(IReadOnlyList<Property> syntax, FieldDeclarationSyntax node)
    {
        if(_model == null)
            return syntax;

        var properties = new List<Property>(syntax);
        var keys = _collector.Constants.KeysOf(node);

        if(keys == null)
        {
            properties.Add(new Property(FieldType.NeededAsConstant, PropertyKind.Meaning, PropertyValue.FromBoolean(false)));
        }
        else
        {
            // with the other files joined, their needs are read and not guessed at
            _constFields.Add(new PendingConstField(properties, keys, !_joinsConstFields && MayBeNeededUnseen(node)));
        }

        return properties;
    }

    /// <summary>
    /// Whether code this walk does not read may need a const field as a constant: another file that can reach the field, or
    /// code of this file that a symbol switches off and that names it.
    /// </summary>
    private bool MayBeNeededUnseen(FieldDeclarationSyntax node)
    {
        foreach(var variable in node.Declaration.Variables)
        {
            if(!IsReachedOnlyInThisFile(_model.GetDeclaredSymbol(variable, CancellationToken.None)))
                return true;

            if(SwitchedOffNames().Contains(variable.Identifier.ValueText))
                return true;
        }

        return false;
    }

    // a private member is reached only inside the type that holds it: that is this file, unless the type has other parts. A
    // type with the file modifier, and all it holds, is reached only in this file, where every part of it is
    private static bool IsReachedOnlyInThisFile(ISymbol field)
    {
        // a type outside every other one has nothing that holds it, even when the code wrongly says private
        for(var member = field; member != null && member.ContainingType != null; member = member.ContainingType)
        {
            if(member.ContainingType.IsFileLocal)
                return true;

            if(member.DeclaredAccessibility == Accessibility.Private && IsWholeInThisFile(member.ContainingType))
                return true;
        }

        return false;
    }

    // code read as a script has no type written around its fields, so what surrounds it is not known
    private static bool IsWholeInThisFile(INamedTypeSymbol type)
    {
        foreach(var part in type.DeclaringSyntaxReferences)
        {
            if(!(part.GetSyntax() is TypeDeclarationSyntax written) || written.Modifiers.Any(SyntaxKind.PartialKeyword))
                return false;
        }

        return true;
    }

    private HashSet<string> SwitchedOffNames()
    {
        if(_switchedOffNames == null)
            _switchedOffNames = ReadSwitchedOffNames(_model.SyntaxTree.GetRoot());

        return _switchedOffNames;
    }

    private static HashSet<string> ReadSwitchedOffNames(SyntaxNode root)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        if(!root.ContainsDirectives)
            return names;

        foreach(var trivia in root.DescendantTrivia())
        {
            if(trivia.IsKind(SyntaxKind.DisabledTextTrivia))
                AddNames(SyntaxFactory.ParseTokens(trivia.ToString()), names);
        }

        return names;
    }

    // the value of a name is without its escapes, and comments and texts are no names
    private static void AddNames(IEnumerable<SyntaxToken> tokens, HashSet<string> names)
    {
        foreach(var token in tokens)
        {
            if(token.IsKind(SyntaxKind.IdentifierToken))
                names.Add(token.ValueText);

            // an interpolated string is one token until it is parsed, and then its holes have tokens of their own
            if(token.IsKind(SyntaxKind.InterpolatedStringToken))
                AddNames(SyntaxFactory.ParseExpression(token.Text).DescendantTokens(), names);
        }
    }

    /// <summary>
    /// Adds what the other side of a comparison with null is, or what a member reached through this is; none on every other
    /// construct, and nothing for a property whose name the compiler cannot resolve.
    /// </summary>
    private void AddConstructMeaning(PropertyList properties, SyntaxNode node, string kind)
    {
        if(_model == null)
            return;

        var operand = NotApplicable;
        var member = NotApplicable;

        if(node is BinaryExpressionSyntax comparison && string.CompareOrdinal(kind, ConstructKinds.NullComparison) == 0)
            operand = ConstructFactWriter.NullComparisonOperand(_model, comparison, CancellationToken.None);

        if(node is MemberAccessExpressionSyntax access && string.CompareOrdinal(kind, ConstructKinds.ThisAccess) == 0)
            member = ConstructFactWriter.ThisAccessMember(_model, access, CancellationToken.None);

        // a name the compiler cannot resolve gives no answer: the property is not written
        if(operand != null)
            properties.Meaning(ConstructType.OperandKind, operand);

        if(member != null)
            properties.Meaning(ConstructType.MemberKind, member);
    }

    private Artifact CreateUsage(IReadOnlyList<Property> properties, UseSpot spot)
    {
        var span = new SourceSpan(spot.Line, spot.Column, spot.Line, spot.Column);

        return new Artifact
        {
            Type = CSharpNames.Usage,
            Language = _file.Language,
            File = _file.Path,
            Span = span,
            Properties = properties,
            Reach = ArtifactReach.OfSpan(span)
        };
    }

    private static Property MeaningText(string name, string value)
    {
        return new Property(name, PropertyKind.Meaning, PropertyValue.FromText(value));
    }
}