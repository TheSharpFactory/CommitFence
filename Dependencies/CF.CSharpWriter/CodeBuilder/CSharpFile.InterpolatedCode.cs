#region Usings
using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
#endregion

namespace CF.CodeGeneration;

/// <summary>
/// The $"..." overloads: the same text as the string overloads of the same name, formatted straight into the file
/// without making a string.
/// </summary>
public static partial class CSharpFile
{
    /// <summary>
    /// The text of an interpolated argument ($"..."), formatted the way the string would have been, waiting to be
    /// copied into the file. It is reused: one line at a time.
    /// </summary>
    private static readonly StringBuilder _pending = new StringBuilder(256);

    /// <summary>
    /// True while an interpolated argument is being formatted and not yet written.
    /// </summary>
    private static bool _pendingInUse;

    /// <summary>
    /// <para>Lets the writer's methods take $"..." without building a string: the compiler formats the argument
    /// straight into the writer (as StringBuilder.Append($"...") does), with the same result as the string.</para>
    /// <para>Callers do not use it by name: CSharpFile.Line($"var x = {value}") picks it on its own.</para>
    /// </summary>
    [InterpolatedStringHandler]
    public ref struct InterpolatedCode
    {
        private StringBuilder.AppendInterpolatedStringHandler _inner;

        /// <summary>
        /// Starts the formatting of one interpolated argument; the compiler calls it before the first part is added.
        /// </summary>
        /// <param name="literalLength">The number of characters in the fixed parts of the interpolated text.</param>
        /// <param name="formattedCount">The number of values placed in the interpolated text.</param>
        public InterpolatedCode(int literalLength, int formattedCount)
        {
            //an argument whose own text writes another interpolated line would mix the two: fail instead
            if(_pendingInUse)
                throw new InvalidOperationException("An interpolated argument of CSharpFile is used inside another one.");

            _pendingInUse = true;
            _pending.Length = 0;
            _inner = new StringBuilder.AppendInterpolatedStringHandler(literalLength, formattedCount, _pending, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Adds a fixed part of the interpolated text.
        /// </summary>
        /// <param name="value">The fixed text between two values.</param>
        public void AppendLiteral(string value)
        {
            _inner.AppendLiteral(value);
        }

        /// <summary>
        /// Adds a text value of the interpolated text.
        /// </summary>
        /// <param name="value">The text to add; null adds nothing.</param>
        public void AppendFormatted(string value)
        {
            _inner.AppendFormatted(value);
        }

        /// <summary>
        /// Adds a text value with its alignment and format.
        /// </summary>
        /// <param name="value">The text to add; null adds nothing.</param>
        /// <param name="alignment">The width of the field the value is aligned in; negative aligns to the left.</param>
        /// <param name="format">The format string of the value; null for none.</param>
        public void AppendFormatted(string value, int alignment = 0, string format = null)
        {
            _inner.AppendFormatted(value, alignment, format);
        }

        /// <summary>
        /// Adds a span of characters as a value of the interpolated text.
        /// </summary>
        /// <param name="value">The characters to add.</param>
        public void AppendFormatted(ReadOnlySpan<char> value)
        {
            _inner.AppendFormatted(value);
        }

        /// <summary>
        /// Adds a span of characters with its alignment and format.
        /// </summary>
        /// <param name="value">The characters to add.</param>
        /// <param name="alignment">The width of the field the value is aligned in; negative aligns to the left.</param>
        /// <param name="format">The format string of the value; null for none.</param>
        public void AppendFormatted(ReadOnlySpan<char> value, int alignment = 0, string format = null)
        {
            _inner.AppendFormatted(value, alignment, format);
        }

        /// <summary>
        /// Adds a value of any type as text.
        /// </summary>
        /// <typeparam name="T">The type of the value.</typeparam>
        /// <param name="value">The value to add.</param>
        public void AppendFormatted<T>(T value)
        {
            _inner.AppendFormatted(value);
        }

        /// <summary>
        /// Adds a value of any type as text, with a format.
        /// </summary>
        /// <typeparam name="T">The type of the value.</typeparam>
        /// <param name="value">The value to add.</param>
        /// <param name="format">The format string of the value; null for none.</param>
        public void AppendFormatted<T>(T value, string format)
        {
            _inner.AppendFormatted(value, format);
        }

        /// <summary>
        /// Adds a value of any type as text, with an alignment.
        /// </summary>
        /// <typeparam name="T">The type of the value.</typeparam>
        /// <param name="value">The value to add.</param>
        /// <param name="alignment">The width of the field the value is aligned in; negative aligns to the left.</param>
        public void AppendFormatted<T>(T value, int alignment)
        {
            _inner.AppendFormatted(value, alignment);
        }

        /// <summary>
        /// Adds a value of any type as text, with an alignment and a format.
        /// </summary>
        /// <typeparam name="T">The type of the value.</typeparam>
        /// <param name="value">The value to add.</param>
        /// <param name="alignment">The width of the field the value is aligned in; negative aligns to the left.</param>
        /// <param name="format">The format string of the value; null for none.</param>
        public void AppendFormatted<T>(T value, int alignment, string format)
        {
            _inner.AppendFormatted(value, alignment, format);
        }

        /// <summary>
        /// Adds an object as text, with an alignment and a format.
        /// </summary>
        /// <param name="value">The object to add; null adds nothing.</param>
        /// <param name="alignment">The width of the field the value is aligned in; negative aligns to the left.</param>
        /// <param name="format">The format string of the value; null for none.</param>
        public void AppendFormatted(object value, int alignment = 0, string format = null)
        {
            _inner.AppendFormatted(value, alignment, format);
        }
    }

    #region Lines
    /// <summary>
    /// Line(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="line">The interpolated statement; the semicolon rule applies to its formatted text.</param>
    public static void Line(ref InterpolatedCode line)
    {
        AppendIndent();
        WritePending(true);
        _b.AppendLine();
    }

    /// <summary>
    /// Line(string, string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="line">The interpolated statement; the semicolon rule applies to its formatted text.</param>
    /// <param name="comment">The comment written after the statement.</param>
    public static void Line(ref InterpolatedCode line, string comment)
    {
        AppendIndent();
        WritePending(true);
        _b.Append(" // ").AppendLine(comment);
    }

    /// <summary>
    /// LineIndented(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="line">The interpolated statement, written one level deeper.</param>
    public static void LineIndented(ref InterpolatedCode line)
    {
        AppendIndentStep();
        Line(ref line);
    }

    /// <summary>
    /// LineNoEnding(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="line">The interpolated line, written as given with no semicolon added.</param>
    public static void LineNoEnding(ref InterpolatedCode line)
    {
        AppendIndent();
        WritePending(false);
        _b.AppendLine();
    }

    /// <summary>
    /// Return(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="expression">The interpolated expression that is returned.</param>
    public static void Return(ref InterpolatedCode expression)
    {
        AppendIndent().Append("return ");
        WritePending(true);
        _b.AppendLine();
    }

    /// <summary>
    /// ReturnNoEnding(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="expression">The interpolated expression that is returned, with no semicolon added.</param>
    public static void ReturnNoEnding(ref InterpolatedCode expression)
    {
        AppendIndent().Append("return ");
        WritePending(false);
        _b.AppendLine();
    }

    /// <summary>
    /// ReturnIndented(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="expression">The interpolated expression that is returned, one level deeper.</param>
    public static void ReturnIndented(ref InterpolatedCode expression)
    {
        AppendIndentStep();
        Return(ref expression);
    }

    /// <summary>
    /// Append(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="text">The interpolated text, appended where the file is.</param>
    public static void Append(ref InterpolatedCode text)
    {
        WritePending(false);
    }

    /// <summary>
    /// AppendIndented(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="text">The interpolated text, appended after the current indentation.</param>
    public static void AppendIndented(ref InterpolatedCode text)
    {
        AppendIndent();
        WritePending(false);
    }

    /// <summary>
    /// Comment(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="comment">The interpolated text of the comment.</param>
    public static void Comment(ref InterpolatedCode comment)
    {
        AppendIndent().Append("// ");
        WritePending(false);
        _b.AppendLine();
    }
    #endregion

    #region Control Flow
    /// <summary>
    /// If(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="condition">The interpolated condition.</param>
    public static void If(ref InterpolatedCode condition)
    {
        AppendIndent().Append("if(");
        WritePending(false);
        _b.AppendLine(")");
    }

    /// <summary>
    /// ElseIf(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="condition">The interpolated condition.</param>
    public static void ElseIf(ref InterpolatedCode condition)
    {
        AppendIndent().Append("else if(");
        WritePending(false);
        _b.AppendLine(")");
    }

    /// <summary>
    /// While(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="condition">The interpolated condition.</param>
    public static void While(ref InterpolatedCode condition)
    {
        AppendIndent().Append("while(");
        WritePending(false);
        _b.AppendLine(")");
    }

    /// <summary>
    /// Switch(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="expression">The interpolated expression that is switched on.</param>
    public static void Switch(ref InterpolatedCode expression)
    {
        AppendIndent().Append("switch(");
        WritePending(false);
        _b.AppendLine(")");
    }

    /// <summary>
    /// Case(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="value">The interpolated constant or pattern of the case.</param>
    public static void Case(ref InterpolatedCode value)
    {
        AppendIndent().Append("case ");
        WritePending(false);
        _b.AppendLine(":");
    }
    #endregion

    #region Statements
    /// <summary>
    /// Throw(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="expression">The interpolated expression that is thrown.</param>
    public static void Throw(ref InterpolatedCode expression)
    {
        PendingStatement("throw ");
    }

    /// <summary>
    /// YieldReturn(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="expression">The interpolated expression that is yielded.</param>
    public static void YieldReturn(ref InterpolatedCode expression)
    {
        PendingStatement("yield return ");
    }

    /// <summary>
    /// UsingDeclaration(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="declaration">The interpolated declaration of the resource.</param>
    public static void UsingDeclaration(ref InterpolatedCode declaration)
    {
        PendingStatement("using ");
    }

    /// <summary>
    /// AwaitUsingDeclaration(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="declaration">The interpolated declaration of the resource.</param>
    public static void AwaitUsingDeclaration(ref InterpolatedCode declaration)
    {
        PendingStatement("await using ");
    }

    /// <summary>
    /// GotoCase(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="value">The interpolated value of the case to jump to.</param>
    public static void GotoCase(ref InterpolatedCode value)
    {
        PendingStatement("goto case ");
    }

    /// <summary>
    /// Goto(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="label">The interpolated name of the label to jump to.</param>
    public static void Goto(ref InterpolatedCode label)
    {
        PendingStatement("goto ");
    }

    /// <summary>
    /// Using(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="resource">The interpolated resource of the using statement.</param>
    public static void Using(ref InterpolatedCode resource)
    {
        PendingHeader("using(", ")");
    }

    /// <summary>
    /// AwaitUsing(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="resource">The interpolated resource of the await using statement.</param>
    public static void AwaitUsing(ref InterpolatedCode resource)
    {
        PendingHeader("await using(", ")");
    }

    /// <summary>
    /// Lock(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="expression">The interpolated expression that is locked.</param>
    public static void Lock(ref InterpolatedCode expression)
    {
        PendingHeader("lock(", ")");
    }

    /// <summary>
    /// Catch(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="declaration">The interpolated declaration of the exception.</param>
    public static void Catch(ref InterpolatedCode declaration)
    {
        PendingHeader("catch(", ")");
    }

    /// <summary>
    /// Fixed(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="declaration">The interpolated declaration of the pinned pointer.</param>
    public static void Fixed(ref InterpolatedCode declaration)
    {
        PendingHeader("fixed(", ")");
    }

    /// <summary>
    /// Label(string) for $"...": the same text, without the string.
    /// </summary>
    /// <param name="label">The interpolated name of the label.</param>
    public static void Label(ref InterpolatedCode label)
    {
        PendingHeader(string.Empty, ":");
    }

    /// <summary>
    /// A statement that ends with the formatted argument: the keyword, the argument, the semicolon rule.
    /// </summary>
    private static void PendingStatement(string keyword)
    {
        AppendIndent().Append(keyword);
        WritePending(true);
        _b.AppendLine();
    }

    /// <summary>
    /// A line with the formatted argument between an opening and a closing text: <c>lock(</c> ... <c>)</c>.
    /// </summary>
    private static void PendingHeader(string opening, string closing)
    {
        AppendIndent().Append(opening);
        WritePending(false);
        _b.AppendLine(closing);
    }
    #endregion

    /// <summary>
    /// Copies the formatted argument into the file; with <paramref name="semicolon"/>, ends it with ';' the way
    /// AddSemicolon does for a string (unless it ends in ';' or ',', and always when it is empty).
    /// </summary>
    private static void WritePending(bool semicolon)
    {
        _b.Append(_pending);

        if(semicolon && (_pending.Length == 0 || NeedsSemicolon(_pending[_pending.Length - 1])))
            _b.Append(';');

        _pending.Length = 0;
        _pendingInUse = false;
    }
}