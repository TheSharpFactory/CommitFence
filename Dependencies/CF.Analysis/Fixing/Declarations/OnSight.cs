using System.Collections.Generic;
using CF.CodeGeneration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CF.Analysis.Fixing.Declarations;

/// <summary>
/// What C# forbids on sight: given the declaration, its syntax and the type directly around it (read once, as
/// <see cref="EnclosingType" />), and the modifiers a value would leave, it says whether the language forbids them and why. It is
/// not the compiler and does not claim to be: only the cases below are listed, and everything else is left to the sentence and to
/// the person.
/// </summary>
internal static class OnSight
{
    /// <summary>
    /// The first thing the modifiers after the change forbid that the modifiers before did not, as a sentence; nothing when the
    /// change forbids nothing new.
    /// </summary>
    /// <param name="site">The facts of the place.</param>
    /// <param name="before">The tokens of the head before the change.</param>
    /// <param name="after">The tokens of the head after the change.</param>
    public static string NewProblem(DeclarationSite site, IReadOnlyList<HeadToken> before, IReadOnlyList<HeadToken> after)
    {
        var known = Problems(site, ModifierTexts.WordsOf(before));

        foreach(var problem in Problems(site, ModifierTexts.WordsOf(after)))
        {
            if(!known.Contains(problem))
                return problem;
        }

        return null;
    }

    /// <summary>
    /// Why the language allows no access modifier at all at the place, as a sentence: an explicit interface implementation, and a
    /// type written with file. Nothing anywhere else.
    /// </summary>
    /// <param name="type">The type of the declaration.</param>
    /// <param name="node">The syntax node of the declaration.</param>
    public static string AccessForbidden(DeclarationType type, SyntaxNode node)
    {
        if(IsExplicitInterfaceImplementation(node))
            return DeclarationReasons.AccessCannotBeWrittenHere("an explicit interface implementation has none");

        var member = node as MemberDeclarationSyntax;

        if(member != null && member.Modifiers.Any(SyntaxKind.FileKeyword))
            return DeclarationReasons.AccessCannotBeWrittenHere("a " + type.Noun + " written with " + RunReasons.Quoted(SyntaxFacts.GetText(SyntaxKind.FileKeyword)) + " has none");

        return null;
    }

    /// <summary>Everything the modifiers forbid at the place, as sentences, in the order of the list of the cases.</summary>
    /// <param name="site">The facts of the place.</param>
    /// <param name="words">The modifier keywords the declaration would have.</param>
    public static List<string> Problems(DeclarationSite site, IReadOnlyList<string> words)
    {
        var problems = new List<string>();
        var kind = site.Model.Artifact;

        AddAbstract(site, words, problems);
        AddMemberKinds(site, words, problems);
        AddProtected(site, words, problems);
        AddStaticMember(site, words, problems);
        AddSealed(kind, words, problems);
        AddClass(site, words, problems);
        AddReadonly(kind, words, problems);
        AddConstructor(site, words, problems);

        return problems;
    }

    // abstract on a member that has a body, on a property that has an initializer or a private accessor, or in a type that has no
    // abstract members.
    private static void AddAbstract(DeclarationSite site, IReadOnlyList<string> words, List<string> problems)
    {
        if(!ModifierKeywords.Has(words, ModifierKeywords.Abstract) || !IsMethodOrProperty(site.Model.Artifact))
            return;

        if(HasBody(site.Node))
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Abstract, "a " + site.Type.Noun + " that has a body cannot be abstract"));

        if(HasInitializer(site.Node))
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Abstract, "a property that has an initializer cannot be abstract"));

        if(HasPrivateAccessor(site.Node))
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Abstract, "a property that has a private accessor cannot be abstract"));

        var around = WhyAroundHasNoAbstract(site);

        if(around != null)
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Abstract, around));
    }

    // A struct has none, and a class or a record that is not abstract has none; where the member is in no such type, the language is left to say.
    private static string WhyAroundHasNoAbstract(DeclarationSite site)
    {
        var around = site.Around;

        if(around.IsStruct)
            return MemberOf(site, "a " + around.Noun) + " cannot be abstract";

        if(around.IsClassLike && !around.IsAbstract)
            return "the " + around.Noun + " around it is not abstract";

        return null;
    }

    // virtual, abstract or override on a field, on a static member or on a private member.
    private static void AddMemberKinds(DeclarationSite site, IReadOnlyList<string> words, List<string> problems)
    {
        var kind = site.Model.Artifact;

        if(kind != ArtifactKind.Field && !IsMethodOrProperty(kind))
            return;

        AddMemberKind(site, words, ModifierKeywords.Virtual, problems);
        AddMemberKind(site, words, ModifierKeywords.Abstract, problems);
        AddMemberKind(site, words, ModifierKeywords.Override, problems);
    }

    private static void AddMemberKind(DeclarationSite site, IReadOnlyList<string> words, string keyword, List<string> problems)
    {
        if(!ModifierKeywords.Has(words, keyword))
            return;

        var why = WhyNotMember(site, words, keyword);

        if(why != null)
            problems.Add(DeclarationReasons.CannotBeWrittenHere(keyword, why));
    }

    private static string WhyNotMember(DeclarationSite site, IReadOnlyList<string> words, string keyword)
    {
        if(site.Model.Artifact == ArtifactKind.Field)
            return "a field cannot be " + keyword;

        if(ModifierKeywords.Has(words, ModifierKeywords.Static))
            return "a static " + site.Type.Noun + " cannot be " + keyword;

        if(IsPrivate(site, words))
            return "a private " + site.Type.Noun + " cannot be " + keyword;

        return WhyNotAround(site, keyword);
    }

    // virtual in a struct, in a sealed class or record, or in a static class.
    private static string WhyNotAround(DeclarationSite site, string keyword)
    {
        if(string.CompareOrdinal(keyword, ModifierKeywords.Virtual) != 0)
            return null;

        var around = site.Around;

        if(around.IsStruct)
            return MemberOf(site, "a " + around.Noun) + " cannot be " + keyword;

        if(around.IsClassLike && around.IsSealed)
            return MemberOf(site, "a sealed " + around.Noun) + " cannot be " + keyword;

        if(around.IsStatic)
            return MemberOf(site, "a static class") + " cannot be " + keyword;

        return null;
    }

    // protected, protected internal or private protected in a struct or a record struct, and on a member of a static class; a type
    // inside a static class may be protected.
    private static void AddProtected(DeclarationSite site, IReadOnlyList<string> words, List<string> problems)
    {
        if(!ModifierKeywords.Has(words, ModifierKeywords.Protected))
            return;

        var around = site.Around;

        if(around.IsStruct)
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Protected, MemberOf(site, "a " + around.Noun) + " cannot be protected"));

        if(around.IsStatic && site.Model.Artifact != ArtifactKind.Class)
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Protected, MemberOf(site, "a static class") + " cannot be protected"));
    }

    // A member of a static class without static; a type inside it may be written without.
    private static void AddStaticMember(DeclarationSite site, IReadOnlyList<string> words, List<string> problems)
    {
        if(!site.Around.IsStatic || site.Model.Artifact == ArtifactKind.Class || ModifierKeywords.Has(words, ModifierKeywords.Static))
            return;

        problems.Add(DeclarationReasons.CannotBeTakenAway(ModifierKeywords.Static, MemberOf(site, "a static class") + " must be static"));
    }

    // sealed on a member that is not override.
    private static void AddSealed(ArtifactKind kind, IReadOnlyList<string> words, List<string> problems)
    {
        if(kind == ArtifactKind.Class || kind == ArtifactKind.Constructor || !ModifierKeywords.Has(words, ModifierKeywords.Sealed))
            return;

        if(!ModifierKeywords.Has(words, ModifierKeywords.Override))
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Sealed, "only a member that is an override can be sealed"));
    }

    // virtual and override on a class; new on a class that is not nested; abstract together with sealed or with static on a class,
    // and static together with sealed; static on a class that has a base list.
    private static void AddClass(DeclarationSite site, IReadOnlyList<string> words, List<string> problems)
    {
        if(site.Model.Artifact != ArtifactKind.Class)
            return;

        var isAbstract = ModifierKeywords.Has(words, ModifierKeywords.Abstract);
        var isStatic = ModifierKeywords.Has(words, ModifierKeywords.Static);

        AddClassInheritance(site, words, problems);

        if(isStatic && ModifierKeywords.Has(words, ModifierKeywords.Sealed))
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Sealed, "a static class cannot be sealed"));

        if(isAbstract && ModifierKeywords.Has(words, ModifierKeywords.Sealed))
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Abstract, "a class cannot be both abstract and sealed"));

        if(isAbstract && isStatic)
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Abstract, "a static class cannot be abstract"));

        if(isStatic && HasBaseList(site.Node))
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Static, "a static class has no base class and implements no interface"));
    }

    private static void AddClassInheritance(DeclarationSite site, IReadOnlyList<string> words, List<string> problems)
    {
        if(ModifierKeywords.Has(words, ModifierKeywords.Virtual))
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Virtual, "a class cannot be virtual"));

        if(ModifierKeywords.Has(words, ModifierKeywords.Override))
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Override, "a class cannot be override"));

        if(ModifierKeywords.Has(words, ModifierKeywords.New) && site.IsTopLevelType)
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.New, "only a class inside another type can be new"));
    }

    // readonly on anything but a field.
    private static void AddReadonly(ArtifactKind kind, IReadOnlyList<string> words, List<string> problems)
    {
        if(kind != ArtifactKind.Field && ModifierKeywords.Has(words, ModifierKeywords.Readonly))
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Readonly, "only a field can be readonly"));
    }

    // static on a constructor that has parameters or an access modifier; any inheritance modifier on a constructor.
    private static void AddConstructor(DeclarationSite site, IReadOnlyList<string> words, List<string> problems)
    {
        if(site.Model.Artifact != ArtifactKind.Constructor)
            return;

        if(ModifierKeywords.Has(words, ModifierKeywords.Static) && (HasParameters(site.Node) || HasAccess(words)))
            problems.Add(DeclarationReasons.CannotBeWrittenHere(ModifierKeywords.Static, "a static constructor has no parameters and no access modifier"));

        foreach(var word in words)
        {
            if(ModifierKeywords.IsInheritance(word))
                problems.Add(DeclarationReasons.CannotBeWrittenHere(word, "a constructor has no inheritance modifier"));
        }
    }

    private static bool IsExplicitInterfaceImplementation(SyntaxNode node)
    {
        var method = node as MethodDeclarationSyntax;

        if(method != null)
            return method.ExplicitInterfaceSpecifier != null;

        var property = node as BasePropertyDeclarationSyntax;

        return property != null && property.ExplicitInterfaceSpecifier != null;
    }

    private static bool IsMethodOrProperty(ArtifactKind kind)
    {
        return kind == ArtifactKind.Method || kind == ArtifactKind.Property;
    }

    private static bool HasAccess(IReadOnlyList<string> words)
    {
        foreach(var word in words)
        {
            if(ModifierKeywords.IsAccess(word))
                return true;
        }

        return false;
    }

    // private written, or no access written in a place where the default is private. private protected is not private.
    private static bool IsPrivate(DeclarationSite site, IReadOnlyList<string> words)
    {
        if(ModifierKeywords.Has(words, ModifierKeywords.Private))
            return !ModifierKeywords.Has(words, ModifierKeywords.Protected);

        if(HasAccess(words))
            return false;

        return DefaultAccess.TryFind(site, out var defaultAccess) && defaultAccess == AccessModifiers.Private;
    }

    private static bool HasBody(SyntaxNode node)
    {
        var method = node as MethodDeclarationSyntax;

        if(method != null)
            return method.Body != null || method.ExpressionBody != null;

        var property = node as PropertyDeclarationSyntax;

        if(property == null)
            return false;

        return property.ExpressionBody != null || HasAccessorBody(property);
    }

    private static bool HasInitializer(SyntaxNode node)
    {
        var property = node as PropertyDeclarationSyntax;

        return property != null && property.Initializer != null;
    }

    private static bool HasPrivateAccessor(SyntaxNode node)
    {
        var property = node as PropertyDeclarationSyntax;

        if(property == null || property.AccessorList == null)
            return false;

        foreach(var accessor in property.AccessorList.Accessors)
        {
            if(IsPrivateAccessor(accessor.Modifiers))
                return true;
        }

        return false;
    }

    // private protected is not private.
    private static bool IsPrivateAccessor(SyntaxTokenList modifiers)
    {
        var words = new List<string>();

        foreach(var modifier in modifiers)
        {
            words.Add(modifier.Text);
        }

        return ModifierKeywords.Has(words, ModifierKeywords.Private) && !ModifierKeywords.Has(words, ModifierKeywords.Protected);
    }

    private static bool HasAccessorBody(PropertyDeclarationSyntax property)
    {
        if(property.AccessorList == null)
            return false;

        foreach(var accessor in property.AccessorList.Accessors)
        {
            if(accessor.Body != null || accessor.ExpressionBody != null)
                return true;
        }

        return false;
    }

    // "a method of a struct": the declaration and the type it stands in.
    private static string MemberOf(DeclarationSite site, string owner)
    {
        return "a " + site.Type.Noun + " of " + owner;
    }

    private static bool HasBaseList(SyntaxNode node)
    {
        var syntax = node as ClassDeclarationSyntax;

        return syntax != null && syntax.BaseList != null && syntax.BaseList.Types.Count > 0;
    }

    private static bool HasParameters(SyntaxNode node)
    {
        var syntax = node as ConstructorDeclarationSyntax;

        return syntax != null && syntax.ParameterList.Parameters.Count > 0;
    }
}