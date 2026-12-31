using System.Collections.Generic;
using CF.Analysis.Reader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Style;

/// <summary>
/// Finds the names the SDK reports as IDE1006 in one source file, in a single pass over its declarations.
/// </summary>
/// <remarks>
/// <para>
/// Kind, accessibility and modifiers are read from the syntax. The model is asked where the syntax does not tell: for a
/// partial type, whose parts share their modifiers, and for a name that breaks its rule and may be reported already or be
/// asked for by an interface.
/// </para>
/// <para>
/// No other file is looked at. A namespace, or a type with a part in several files, is therefore checked once in each of
/// them.
/// </para>
/// </remarks>
internal sealed class NamingChecks
{
    private static readonly int _namespace = NamingGroup.Kind("namespace");
    private static readonly int _class = NamingGroup.Kind("class");
    private static readonly int _struct = NamingGroup.Kind("struct");
    private static readonly int _interface = NamingGroup.Kind("interface");
    private static readonly int _enum = NamingGroup.Kind("enum");
    private static readonly int _delegate = NamingGroup.Kind("delegate");
    private static readonly int _property = NamingGroup.Kind("property");
    private static readonly int _method = NamingGroup.Kind("method");
    private static readonly int _field = NamingGroup.Kind("field");
    private static readonly int _event = NamingGroup.Kind("event");
    private static readonly int _parameter = NamingGroup.Kind("parameter");
    private static readonly int _typeParameter = NamingGroup.Kind("type_parameter");
    private static readonly int _localVariable = NamingGroup.Kind("local");
    private static readonly int _localFunction = NamingGroup.Kind("local_function");

    private static readonly int _public = NamingGroup.Access("public");
    private static readonly int _internal = NamingGroup.Access("internal");
    private static readonly int _private = NamingGroup.Access("private");
    private static readonly int _protected = NamingGroup.Access("protected");
    private static readonly int _protectedInternal = NamingGroup.Access("protected_internal");
    private static readonly int _privateProtected = NamingGroup.Access("private_protected");
    private static readonly int _local = NamingGroup.Access("local");

    private static readonly int _abstract = NamingGroup.Modifier("abstract");
    private static readonly int _async = NamingGroup.Modifier("async");
    private static readonly int _const = NamingGroup.Modifier("const");
    private static readonly int _readonly = NamingGroup.Modifier("readonly");
    private static readonly int _static = NamingGroup.Modifier("static");

    private readonly SemanticModel _model;
    private readonly IReadOnlyList<NamingRule> _rules;
    private readonly SourceLines _lines;
    private readonly NamingResult _result = new NamingResult();

    // the reported ones of those that a file can declare in several places
    private readonly HashSet<ISymbol> _reported = new HashSet<ISymbol>(SymbolEqualityComparer.Default);

    private NamingChecks(SemanticModel model, IReadOnlyList<NamingRule> rules)
    {
        _model = model;
        _rules = rules;
        _lines = new SourceLines(model.SyntaxTree);
    }

    /// <summary>
    /// Finds the names that are not spelled as their rule wants. Without rules the file is not looked at.
    /// </summary>
    /// <param name="model">The model the file's analysis already has.</param>
    /// <param name="rules">The naming rules as they hold for the file, those that are turned off included.</param>
    /// <returns>The names, and whether one was left out for want of evidence.</returns>
    public static NamingResult Find(SemanticModel model, IReadOnlyList<NamingRule> rules)
    {
        var checks = new NamingChecks(model, rules);

        if(rules.Count > 0)
            checks.CheckFile();

        return checks._result;
    }

    private void CheckFile()
    {
        var root = _model.SyntaxTree.GetRoot();
        var nodes = CanReportLocal() ? root.DescendantNodes() : root.DescendantNodes(HoldsMembers);

        foreach(var node in nodes)
        {
            if(node is MemberDeclarationSyntax member)
            {
                CheckMember(member);
            }
            else
            {
                CheckPart(node);
            }
        }
    }

    /// <summary>
    /// Whether a rule that is turned on is for something that is declared inside other code.
    /// </summary>
    private bool CanReportLocal()
    {
        var kinds = _localVariable | _localFunction | _parameter | _typeParameter;
        var modifiers = _async | _const | _static;

        foreach(var rule in _rules)
        {
            if(rule.Option != null && rule.Group.Matches(kinds, _local, modifiers))
                return true;
        }

        return false;
    }

    private static bool HoldsMembers(SyntaxNode node)
    {
        return !(node is StatementSyntax) && !(node is ExpressionSyntax);
    }

    // the names of fields and of events without accessors are in their declarators
    private void CheckMember(MemberDeclarationSyntax member)
    {
        if(member is BaseNamespaceDeclarationSyntax declaredNamespace)
        {
            CheckNamespace(declaredNamespace.Name, declaredNamespace, 0);
        }
        else if(member is BaseTypeDeclarationSyntax type)
        {
            CheckType(type, type.Identifier);
        }
        else if(member is DelegateDeclarationSyntax declaredDelegate)
        {
            CheckType(declaredDelegate, declaredDelegate.Identifier);
        }
        else if(member is MethodDeclarationSyntax method)
        {
            CheckTypeMember(method, method.Identifier, _method);
        }
        else if(member is PropertyDeclarationSyntax property)
        {
            CheckTypeMember(property, property.Identifier, _property);
        }
        else if(member is EventDeclarationSyntax declaredEvent)
        {
            CheckTypeMember(declaredEvent, declaredEvent.Identifier, _event);
        }
    }

    private void CheckPart(SyntaxNode node)
    {
        switch(node.Kind())
        {
            case SyntaxKind.VariableDeclarator:
                CheckDeclarator((VariableDeclaratorSyntax)node);
                break;
            case SyntaxKind.Parameter:
                CheckParameter((ParameterSyntax)node);
                break;
            case SyntaxKind.TypeParameter:
                CheckTypeParameter((TypeParameterSyntax)node);
                break;
            case SyntaxKind.LocalFunctionStatement:
                CheckLocalFunction((LocalFunctionStatementSyntax)node);
                break;
            case SyntaxKind.ForEachStatement:
                Check(((ForEachStatementSyntax)node).Identifier, _localVariable, _local, 0);
                break;
            case SyntaxKind.CatchDeclaration:
                Check(((CatchDeclarationSyntax)node).Identifier, _localVariable, _local, 0);
                break;
            case SyntaxKind.SingleVariableDesignation:
                Check(((SingleVariableDesignationSyntax)node).Identifier, _localVariable, _local, 0);
                break;
        }
    }

    /// <summary>
    /// Checks each part of a namespace's name by itself.
    /// </summary>
    /// <param name="name">The name, or what stands before one of its dots.</param>
    /// <param name="declaration">The declaration.</param>
    /// <param name="inner">How many parts come after <paramref name="name" />.</param>
    private void CheckNamespace(NameSyntax name, BaseNamespaceDeclarationSyntax declaration, int inner)
    {
        var last = name as SimpleNameSyntax;

        if(name is QualifiedNameSyntax qualified)
        {
            CheckNamespace(qualified.Left, declaration, inner + 1);
            last = qualified.Right;
        }

        if(last == null)
            return;

        var rule = BrokenRule(last.Identifier, _namespace, _public, _static);

        if(rule == null)
            return;

        var symbol = (ISymbol)_model.GetDeclaredSymbol(declaration);

        for(var i = 0; i < inner; i++)
        {
            symbol = symbol.ContainingNamespace;
        }

        ReportOnce(rule, last.Identifier, symbol);
    }

    private void CheckType(MemberDeclarationSyntax type, SyntaxToken identifier)
    {
        var rule = BrokenRule(identifier, KindOf(type), AccessOf(type), ModifiersOfType(type));

        if(rule != null)
            ReportOnce(rule, identifier, _model.GetDeclaredSymbol(type));
    }

    private static int KindOf(MemberDeclarationSyntax type)
    {
        switch(type.Kind())
        {
            case SyntaxKind.ClassDeclaration:
            case SyntaxKind.RecordDeclaration:
                return _class;
            case SyntaxKind.StructDeclaration:
            case SyntaxKind.RecordStructDeclaration:
                return _struct;
            case SyntaxKind.InterfaceDeclaration:
                return _interface;
            case SyntaxKind.EnumDeclaration:
                return _enum;
            case SyntaxKind.DelegateDeclaration:
                return _delegate;
            default:
                // an extension block has no name
                return 0;
        }
    }

    /// <summary>
    /// Checks a method, a property or an event, unless its name is decided elsewhere.
    /// </summary>
    private void CheckTypeMember(MemberDeclarationSyntax member, SyntaxToken identifier, int kind)
    {
        if(member.Modifiers.Any(SyntaxKind.OverrideKeyword) || member.Modifiers.Any(SyntaxKind.ExternKeyword) || IsExplicit(member))
            return;

        var access = AccessOf(member);
        var modifiers = ModifiersOf(member.Modifiers);

        if(IsImplicitlyAbstract(member))
            modifiers |= _abstract;

        var rule = BrokenRule(identifier, kind, access, modifiers);

        if(rule == null)
            return;

        if(access == _public && !(member.Parent is InterfaceDeclarationSyntax))
        {
            ReportUnlessImplementation(rule, identifier, _model.GetDeclaredSymbol(identifier.Parent));
        }
        else
        {
            Report(rule, identifier);
        }
    }

    private void CheckDeclarator(VariableDeclaratorSyntax declarator)
    {
        var owner = declarator.Parent.Parent;

        if(owner is FieldDeclarationSyntax field)
        {
            Check(declarator.Identifier, _field, AccessOf(field), ModifiersOfField(field));
        }
        else if(owner is EventFieldDeclarationSyntax declaredEvent)
        {
            CheckTypeMember(declaredEvent, declarator.Identifier, _event);
        }
        else
        {
            var isConst = owner is LocalDeclarationStatementSyntax local && local.IsConst;

            Check(declarator.Identifier, _localVariable, _local, isConst ? _const : 0);
        }
    }

    private void CheckLocalFunction(LocalFunctionStatementSyntax function)
    {
        if(!function.Modifiers.Any(SyntaxKind.ExternKeyword))
            Check(function.Identifier, _localFunction, _local, ModifiersOf(function.Modifiers));
    }

    private void CheckParameter(ParameterSyntax parameter)
    {
        var owner = parameter.Parent is BaseParameterListSyntax list ? list.Parent : parameter.Parent;

        if(owner is RecordDeclarationSyntax)
        {
            CheckPositional(parameter);
        }
        else
        {
            Check(parameter.Identifier, _parameter, AccessOfParameters(owner), 0);
        }
    }

    /// <summary>
    /// Checks the property that a record makes of a parameter. A record that has or inherits a property of that name makes
    /// none, and the parameter is then only there to go with it.
    /// </summary>
    private void CheckPositional(ParameterSyntax parameter)
    {
        var rule = BrokenRule(parameter.Identifier, _property, _public, 0);

        if(rule == null)
            return;

        var record = _model.GetDeclaredSymbol(parameter).ContainingType;

        if(HasUnresolvedBase(record))
        {
            _result.RecordMissingBinding();

            return;
        }

        foreach(var member in record.GetMembers(parameter.Identifier.ValueText))
        {
            if(member is IPropertySymbol && member.Locations[0].SourceSpan == parameter.Identifier.Span)
                ReportUnlessImplementation(rule, parameter.Identifier, member);
        }
    }

    private static bool HasUnresolvedBase(INamedTypeSymbol type)
    {
        for(var current = type.BaseType; current != null; current = current.BaseType)
        {
            if(current.TypeKind == TypeKind.Error)
                return true;
        }

        return false;
    }

    private void CheckTypeParameter(TypeParameterSyntax parameter)
    {
        var rule = BrokenRule(parameter.Identifier, _typeParameter, AccessInside(parameter.Parent.Parent), 0);

        // each part of a partial type writes them again
        if(rule != null)
            ReportOnce(rule, parameter.Identifier, _model.GetDeclaredSymbol(parameter));
    }

    private void Check(SyntaxToken identifier, int kind, int access, int modifiers)
    {
        var rule = BrokenRule(identifier, kind, access, modifiers);

        if(rule != null)
            Report(rule, identifier);
    }

    /// <summary>
    /// The rule that is used for a name, when it is turned on and the name is not spelled as it wants; null otherwise.
    /// </summary>
    private NamingRule BrokenRule(SyntaxToken identifier, int kind, int access, int modifiers)
    {
        // a name can be left out, as in "catch(Exception)", or still be missing
        if(!identifier.IsKind(SyntaxKind.IdentifierToken) || identifier.IsMissing)
            return null;

        var rule = NamingRule.Select(_rules, kind, access, modifiers);

        if(rule == null || rule.Option == null || rule.Convention.Accepts(identifier.ValueText))
            return null;

        return rule;
    }

    private void Report(NamingRule rule, SyntaxToken identifier)
    {
        _result.Add(new NamingMatch(rule, identifier.ValueText, _lines.SpanOf(identifier)));
    }

    private void ReportOnce(NamingRule rule, SyntaxToken identifier, ISymbol symbol)
    {
        if(_reported.Add(symbol))
            Report(rule, identifier);
    }

    private void ReportUnlessImplementation(NamingRule rule, SyntaxToken identifier, ISymbol member)
    {
        var isImplementation = NamingContracts.IsImplementation(_model, member);

        if(!isImplementation.HasValue)
        {
            _result.RecordMissingBinding();
        }
        else if(!isImplementation.Value)
        {
            Report(rule, identifier);
        }
    }

    /// <summary>
    /// The accessibility of what is declared in the header of a declaration: that of the declaration, and "local" for a local
    /// function or a lambda.
    /// </summary>
    private int AccessInside(SyntaxNode owner)
    {
        // an extension block is public, whatever the accessibility of the class around it
        if(owner is ExtensionBlockDeclarationSyntax)
            return _public;

        return owner is MemberDeclarationSyntax member ? AccessOf(member) : _local;
    }

    /// <summary>
    /// The accessibility of parameters. Those of a delegate belong to its Invoke method, and those of a type to its primary
    /// constructor, whatever the accessibility of the type.
    /// </summary>
    private int AccessOfParameters(SyntaxNode owner)
    {
        if(owner is DelegateDeclarationSyntax)
            return _public;

        if(owner is TypeDeclarationSyntax type && !(owner is ExtensionBlockDeclarationSyntax))
            return (ModifiersOfType(type) & _abstract) != 0 ? _protected : _public;

        return AccessInside(owner);
    }

    private int AccessOf(MemberDeclarationSyntax member)
    {
        if(IsPartialType(member))
            return AccessOf(_model.GetDeclaredSymbol(member).DeclaredAccessibility);

        if(IsExplicit(member))
            return _private;

        var isProtected = member.Modifiers.Any(SyntaxKind.ProtectedKeyword);

        if(member.Modifiers.Any(SyntaxKind.PublicKeyword))
            return _public;

        if(member.Modifiers.Any(SyntaxKind.InternalKeyword))
            return isProtected ? _protectedInternal : _internal;

        if(member.Modifiers.Any(SyntaxKind.PrivateKeyword))
            return isProtected ? _privateProtected : _private;

        return isProtected ? _protected : DefaultAccessOf(member);
    }

    private static int AccessOf(Accessibility access)
    {
        switch(access)
        {
            case Accessibility.Public:
                return _public;
            case Accessibility.Internal:
                return _internal;
            case Accessibility.Protected:
                return _protected;
            case Accessibility.ProtectedOrInternal:
                return _protectedInternal;
            case Accessibility.ProtectedAndInternal:
                return _privateProtected;
            default:
                return _private;
        }
    }

    private static int DefaultAccessOf(MemberDeclarationSyntax member)
    {
        if(member.Parent is InterfaceDeclarationSyntax)
            return _public;

        return member.Parent is TypeDeclarationSyntax ? _private : _internal;
    }

    // any part can be the one that has the modifiers of the type
    private static bool IsPartialType(MemberDeclarationSyntax member)
    {
        return member is TypeDeclarationSyntax && member.Modifiers.Any(SyntaxKind.PartialKeyword);
    }

    private static bool IsExplicit(MemberDeclarationSyntax member)
    {
        if(member is MethodDeclarationSyntax method)
            return method.ExplicitInterfaceSpecifier != null;

        if(member is BasePropertyDeclarationSyntax property)
            return property.ExplicitInterfaceSpecifier != null;

        if(member is OperatorDeclarationSyntax declaredOperator)
            return declaredOperator.ExplicitInterfaceSpecifier != null;

        return member is ConversionOperatorDeclarationSyntax conversion && conversion.ExplicitInterfaceSpecifier != null;
    }

    private int ModifiersOfType(MemberDeclarationSyntax type)
    {
        if(type is InterfaceDeclarationSyntax)
            return _abstract;

        if(!IsPartialType(type))
            return ModifiersOf(type.Modifiers);

        var symbol = _model.GetDeclaredSymbol(type);

        if(symbol.IsStatic)
            return _static;

        return symbol.IsAbstract ? _abstract : 0;
    }

    private static int ModifiersOfField(FieldDeclarationSyntax field)
    {
        var modifiers = ModifiersOf(field.Modifiers);

        if(field.Modifiers.Any(SyntaxKind.ConstKeyword))
            modifiers |= _const | _static;

        if(field.Modifiers.Any(SyntaxKind.ReadOnlyKeyword))
            modifiers |= _readonly;

        return modifiers;
    }

    // "readonly" counts for fields alone, not for a struct or its members
    private static int ModifiersOf(SyntaxTokenList written)
    {
        var modifiers = 0;

        if(written.Any(SyntaxKind.AbstractKeyword))
            modifiers |= _abstract;

        if(written.Any(SyntaxKind.AsyncKeyword))
            modifiers |= _async;

        if(written.Any(SyntaxKind.StaticKeyword))
            modifiers |= _static;

        return modifiers;
    }

    /// <summary>
    /// Whether a member of an interface is abstract without saying so: it leaves its code to the types that implement it.
    /// </summary>
    private static bool IsImplicitlyAbstract(MemberDeclarationSyntax member)
    {
        if(!(member.Parent is InterfaceDeclarationSyntax))
            return false;

        if(member.Modifiers.Any(SyntaxKind.StaticKeyword) || member.Modifiers.Any(SyntaxKind.PartialKeyword))
            return false;

        if(member is MethodDeclarationSyntax method)
            return method.Body == null && method.ExpressionBody == null;

        if(member is PropertyDeclarationSyntax property && property.ExpressionBody != null)
            return false;

        return !(member is BasePropertyDeclarationSyntax declaration) || !HasCode(declaration.AccessorList);
    }

    private static bool HasCode(AccessorListSyntax accessors)
    {
        if(accessors == null)
            return false;

        foreach(var accessor in accessors.Accessors)
        {
            if(accessor.Body != null || accessor.ExpressionBody != null)
                return true;
        }

        return false;
    }
}