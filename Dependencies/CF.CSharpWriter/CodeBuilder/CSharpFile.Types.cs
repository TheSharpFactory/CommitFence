namespace CF.CodeGeneration;

/// <summary>
/// Type declarations: classes, structs, interfaces, records, enums and delegates. Every Open method writes the
/// declaration and '{' and indents what follows; close the type with CloseType. The name is everything between the
/// keyword and the base list, so it carries the type parameters and a primary constructor
/// ("Repository&lt;T&gt;(string connection)"); the modifiers are the text before the keyword ("public sealed partial"),
/// empty or null for none.
/// </summary>
public static partial class CSharpFile
{
    //the head of the type being written, filled in for each declaration and reused: writing allocates nothing
    private static readonly TypeHead _typeHead = new TypeHead();

    #region Classes, Structs and Interfaces
    /// <summary>
    /// Closes a type opened with one of the Open methods: '}'.
    /// </summary>
    public static void CloseType()
    {
        CloseBlock();
    }

    /// <summary>
    /// Opens a class: <c>modifiers class name : baseList</c>, the where clauses on their own line, then '{'.
    /// </summary>
    /// <param name="modifiers">The text before the keyword ("public sealed partial"); null or empty for none.</param>
    /// <param name="name">The name of the class, with its type parameters.</param>
    /// <param name="baseList">What follows the ':' ("Base(name), IDisposable"); null for none.</param>
    /// <param name="constraints">The where clauses ("where T : class"); null for none.</param>
    public static void OpenClass(string modifiers, string name, string baseList = null, string constraints = null)
    {
        var head = FillTypeHead("class", modifiers, name, baseList);

        head.Constraints = constraints;
        OpenType(head);
    }

    /// <summary>
    /// Opens a struct: <c>modifiers struct name : baseList</c>, the where clauses on their own line, then '{'.
    /// </summary>
    /// <param name="modifiers">The text before the keyword ("public readonly"); null or empty for none.</param>
    /// <param name="name">The name of the struct, with its type parameters.</param>
    /// <param name="baseList">What follows the ':' ("IEquatable&lt;Point&gt;"); null for none.</param>
    /// <param name="constraints">The where clauses ("where T : class"); null for none.</param>
    public static void OpenStruct(string modifiers, string name, string baseList = null, string constraints = null)
    {
        var head = FillTypeHead("struct", modifiers, name, baseList);

        head.Constraints = constraints;
        OpenType(head);
    }

    /// <summary>
    /// Opens an interface: <c>modifiers interface name : baseList</c>, the where clauses on their own line, then '{'.
    /// </summary>
    /// <param name="modifiers">The text before the keyword ("public partial"); null or empty for none.</param>
    /// <param name="name">The name of the interface, with its type parameters.</param>
    /// <param name="baseList">What follows the ':' ("IDisposable"); null for none.</param>
    /// <param name="constraints">The where clauses ("where T : class"); null for none.</param>
    public static void OpenInterface(string modifiers, string name, string baseList = null, string constraints = null)
    {
        var head = FillTypeHead("interface", modifiers, name, baseList);

        head.Constraints = constraints;
        OpenType(head);
    }
    #endregion

    #region Records
    /// <summary>
    /// Opens a record class with a body: <c>modifiers record name : baseList</c>, then '{'.
    /// </summary>
    /// <param name="modifiers">The text before the keyword ("public sealed"); null or empty for none.</param>
    /// <param name="name">The name of the record, with its type parameters and its primary constructor.</param>
    /// <param name="baseList">What follows the ':' ("Base(name)"); null for none.</param>
    /// <param name="constraints">The where clauses ("where T : class"); null for none.</param>
    public static void OpenRecord(string modifiers, string name, string baseList = null, string constraints = null)
    {
        var head = FillTypeHead("record", modifiers, name, baseList);

        head.Constraints = constraints;
        OpenType(head);
    }

    /// <summary>
    /// Opens a record struct with a body: <c>modifiers record struct name : baseList</c>, then '{'.
    /// </summary>
    /// <param name="modifiers">The text before the keyword ("public readonly"); null or empty for none.</param>
    /// <param name="name">The name of the record struct, with its type parameters and its primary constructor.</param>
    /// <param name="baseList">What follows the ':' ("IComparable&lt;Point&gt;"); null for none.</param>
    /// <param name="constraints">The where clauses ("where T : class"); null for none.</param>
    public static void OpenRecordStruct(string modifiers, string name, string baseList = null, string constraints = null)
    {
        var head = FillTypeHead("record struct", modifiers, name, baseList);

        head.Constraints = constraints;
        OpenType(head);
    }

    /// <summary>
    /// A positional record class without a body, one statement: <c>public record Person(string Name);</c>
    /// </summary>
    /// <param name="modifiers">The text before the keyword ("public sealed"); null or empty for none.</param>
    /// <param name="name">The name of the record, with its primary constructor ("Person(string Name)").</param>
    /// <param name="baseList">What follows the ':' ("Base(name)"); null for none.</param>
    /// <param name="constraints">The where clauses ("where T : class"); null for none.</param>
    public static void Record(string modifiers, string name, string baseList = null, string constraints = null)
    {
        var head = FillTypeHead("record", modifiers, name, baseList);

        head.Constraints = constraints;
        TypeWithoutBody(head);
    }

    /// <summary>
    /// A positional record struct without a body, one statement: <c>public record struct Point(int X, int Y);</c>
    /// </summary>
    /// <param name="modifiers">The text before the keyword ("public readonly"); null or empty for none.</param>
    /// <param name="name">The name of the record struct, with its primary constructor ("Point(int X, int Y)").</param>
    /// <param name="baseList">What follows the ':' ("IComparable&lt;Point&gt;"); null for none.</param>
    /// <param name="constraints">The where clauses ("where T : class"); null for none.</param>
    public static void RecordStruct(string modifiers, string name, string baseList = null, string constraints = null)
    {
        var head = FillTypeHead("record struct", modifiers, name, baseList);

        head.Constraints = constraints;
        TypeWithoutBody(head);
    }
    #endregion

    #region Enums
    /// <summary>
    /// Opens an enum: <c>modifiers enum name : underlyingType</c>, then '{'. Write its members with EnumMember.
    /// </summary>
    /// <param name="modifiers">The text before the keyword ("public"); null or empty for none.</param>
    /// <param name="name">The name of the enum.</param>
    /// <param name="underlyingType">"byte", "long"...; null for int.</param>
    public static void OpenEnum(string modifiers, string name, string underlyingType = null)
    {
        OpenType(FillTypeHead("enum", modifiers, name, underlyingType));
    }

    /// <summary>
    /// An enum member: <c>Name,</c> (the comma after the last member is valid C#).
    /// </summary>
    /// <param name="name">The name of the member.</param>
    public static void EnumMember(string name)
    {
        AppendIndent().Append(name).AppendLine(",");
    }

    /// <summary>
    /// An enum member with its value: <c>Name = value,</c>
    /// </summary>
    /// <param name="name">The name of the member.</param>
    /// <param name="value">The value of the member as C#.</param>
    public static void EnumMember(string name, string value)
    {
        AppendIndent().Append(name).Append(" = ").Append(value).AppendLine(",");
    }
    #endregion

    #region Delegates
    /// <summary>
    /// A delegate type: <c>modifiers delegate returnType name(parameters);</c>
    /// </summary>
    /// <param name="modifiers">The text before the keyword ("public"); null or empty for none.</param>
    /// <param name="returnType">The return type of the delegate.</param>
    /// <param name="name">The name of the delegate, with its type parameters.</param>
    /// <param name="parameters">The text between the parentheses; null or empty for none.</param>
    public static void Delegate(string modifiers, string returnType, string name, string parameters)
    {
        Delegate(FillMethodHead(modifiers, returnType, name, parameters));
    }

    /// <summary>
    /// A delegate type: <c>modifiers delegate returnType name(parameters);</c>, the where clauses before the ';'.
    /// </summary>
    /// <param name="head">The parts of the delegate: its modifiers, return type, name, parameters and where clauses.</param>
    public static void Delegate(MethodHead head)
    {
        AppendDeclarationStart(head.Modifiers)
          .Append("delegate ")
          .Append(head.ReturnType)
          .Append(' ')
          .Append(head.Name)
          .Append('(')
          .Append(head.Parameters)
          .Append(')');
        AppendClause(head.Constraints);
        _b.AppendLine(";");
    }
    #endregion

    #region Attributes
    /// <summary>
    /// An attribute on its own line, at the current indentation: <c>[attribute]</c>. A target goes in the text
    /// ("assembly: InternalsVisibleTo(\"Tests\")").
    /// </summary>
    /// <param name="attribute">The attribute as C#, without the brackets.</param>
    public static void Attribute(string attribute)
    {
        AppendIndent().Append('[').Append(attribute).AppendLine("]");
    }
    #endregion

    #region Declaration Helpers
    private static TypeHead FillTypeHead(string keyword, string modifiers, string name, string baseList)
    {
        _typeHead.Modifiers = modifiers;
        _typeHead.Keyword = keyword;
        _typeHead.Name = name;
        _typeHead.BaseList = baseList;
        _typeHead.Constraints = null;
        return _typeHead;
    }

    private static void OpenType(TypeHead head)
    {
        AppendTypeDeclaration(head);
        AppendClause(head.Constraints);
        _b.AppendLine();
        OpenBlock();
    }

    private static void TypeWithoutBody(TypeHead head)
    {
        AppendTypeDeclaration(head);
        AppendClause(head.Constraints);
        _b.AppendLine(";");
    }

    private static void AppendTypeDeclaration(TypeHead head)
    {
        AppendDeclarationStart(head.Modifiers).Append(head.Keyword).Append(' ').Append(head.Name);

        if(HasText(head.BaseList))
            _b.Append(" : ").Append(head.BaseList);
    }
    #endregion
}