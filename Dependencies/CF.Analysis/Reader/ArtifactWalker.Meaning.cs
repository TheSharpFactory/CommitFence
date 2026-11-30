using System;
using System.Collections.Generic;
using System.Threading;
using CF.Analysis.Catalog;
using CF.Analysis.Catalog.Types;
using CF.Analysis.Facts;
using CF.Core.Code;
using Microsoft.CodeAnalysis;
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

    /// <summary>The const fields whose answer waits for the other files; empty unless the walker was asked to join them.</summary>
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
            foreach(var spot in group.Spots)
            {
                _artifacts.Add(CreateUsage(group.Target, spot));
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
    /// a const field, the answer is added when the other files are read, or not at all when they are not joined.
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
        else if(_joinsConstFields)
        {
            _constFields.Add(new PendingConstField(properties, keys));
        }

        return properties;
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

    private Artifact CreateUsage(UseTarget target, UseSpot spot)
    {
        var properties = new PropertyList()
            .Meaning(CSharpNames.Target, target.Used)
            .Meaning(CSharpNames.TargetType, target.TypeName)
            .Meaning(CSharpNames.TargetAssembly, target.Assembly)
            .Meaning(UsageType.WrittenName, spot.Detail.WrittenName)
            .Meaning(UsageType.IsCall, spot.Detail.IsCall)
            .Meaning(UsageType.TypeArguments, spot.Detail.TypeArguments)
            .Meaning(UsageType.PassedParameterTypes, spot.Detail.PassedParameterTypes)
            .ToList();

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