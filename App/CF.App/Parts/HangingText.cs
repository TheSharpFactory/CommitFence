using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using CF.App.Review;
using CF.App.Rules.Page.Code;

namespace CF.App.Parts;

/// <summary>
/// One line of code or of a settings file in a monospaced font that wraps when it does not fit: its own indent is kept, and its
/// rest continues four characters right of where the line's text starts. Nothing is cut and nothing scrolls sideways. A line may
/// come in coloured runs (see <see cref="CodeSegment"/>).
/// </summary>
internal sealed class HangingText : TextBlock
{
    private static int FewestAfterIndent { get; } = 4;

    public static readonly StyledProperty<string> LineProperty = AvaloniaProperty.Register<HangingText, string>(nameof(Line), string.Empty);

    public static readonly StyledProperty<IReadOnlyList<CodeSegment>> SegmentsProperty = AvaloniaProperty.Register<HangingText, IReadOnlyList<CodeSegment>>(nameof(Segments));

    public static readonly StyledProperty<int> ContinuationIndentProperty = AvaloniaProperty.Register<HangingText, int>(nameof(ContinuationIndent), 4);

    private string _builtFor;

    static HangingText()
    {
        LineProperty.Changed.AddClassHandler<HangingText>(OnTextPropertyChanged);
        SegmentsProperty.Changed.AddClassHandler<HangingText>(OnTextPropertyChanged);
        ContinuationIndentProperty.Changed.AddClassHandler<HangingText>(OnTextPropertyChanged);
    }

    public HangingText()
    {
        TextWrapping = TextWrapping.NoWrap;
        ActualThemeVariantChanged += OnThemeVariantChanged;
    }

    private static void OnTextPropertyChanged(HangingText text, AvaloniaPropertyChangedEventArgs e)
    {
        text.Rebuild();
    }

    private void OnThemeVariantChanged(object sender, EventArgs e)
    {
        Rebuild();
    }

    /// <summary>
    /// The line, when it has one colour. A line in coloured runs gives <see cref="Segments"/> instead.
    /// </summary>
    public string Line
    {
        get
        {
            return GetValue(LineProperty);
        }
        set
        {
            SetValue(LineProperty, value);
        }
    }

    public IReadOnlyList<CodeSegment> Segments
    {
        get
        {
            return GetValue(SegmentsProperty);
        }
        set
        {
            SetValue(SegmentsProperty, value);
        }
    }

    /// <summary>
    /// How many characters a continued row is set in from the line's own start: 4.
    /// </summary>
    public int ContinuationIndent
    {
        get
        {
            return GetValue(ContinuationIndentProperty);
        }
        set
        {
            SetValue(ContinuationIndentProperty, value);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = availableSize.Width - Padding.Left - Padding.Right;
        var columns = double.IsInfinity(width) ? int.MaxValue : Math.Max(1, (int)Math.Floor(width / CharacterWidth()));

        Fill(columns);
        return base.MeasureOverride(availableSize);
    }

    private void Rebuild()
    {
        _builtFor = null;
        InvalidateMeasure();
    }

    private double CharacterWidth()
    {
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        var width = new FormattedText("M", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, FontSize, null).Width;

        return width > 0 ? width : FontSize * 0.6;
    }

    /// <summary>
    /// Sets the runs of the text with a break before each place where the line wraps, followed by the continuation's indent.
    /// </summary>
    private void Fill(int columns)
    {
        var segments = Segments != null ? Segments : new List<CodeSegment> { new CodeSegment(Line, null) };
        var text = ConcatText(segments);
        var key = $"{columns}|{ActualThemeVariant}|{text}|{ContinuationIndent}|{JoinBrushNames(segments)}";

        if(key == _builtFor || Inlines == null)
            return;

        _builtFor = key;
        Inlines.Clear();
        var indent = text.Length - text.TrimStart(' ').Length;
        var continuedIndent = Math.Min(indent + ContinuationIndent, Math.Max(0, columns - FewestAfterIndent));
        var breaks = WrapPoints(text, columns, indent, continuedIndent);
        var prefix = new string(' ', continuedIndent);
        var position = 0;

        foreach(var segment in segments)
        {
            var span = segment.Text.AsSpan();
            var start = 0;

            for(var i = 0; i < span.Length; i++)
            {
                if(!breaks.Contains(position + i))
                    continue;

                AddRun(span.Slice(start, i - start).ToString(), segment.BrushName);
                Inlines.Add(new LineBreak());
                Inlines.Add(new Run(prefix));
                start = i;
            }

            AddRun(span.Slice(start).ToString(), segment.BrushName);
            position += span.Length;
        }
    }

    private static string ConcatText(IReadOnlyList<CodeSegment> segments)
    {
        var builder = new StringBuilder();

        foreach(var segment in segments)
        {
            builder.Append(segment.Text);
        }

        return builder.ToString();
    }

    private static string JoinBrushNames(IReadOnlyList<CodeSegment> segments)
    {
        var names = new string[segments.Count];

        for(var i = 0; i < segments.Count; i++)
        {
            names[i] = segments[i].BrushName;
        }

        return string.Join('\u0001', names);
    }

    private void AddRun(string text, string brushName)
    {
        if(text.Length == 0)
            return;

        var run = new Run(text);

        if(brushName != null)
            run.Foreground = ThemeBrushes.Find(this, brushName);

        Inlines.Add(run);
    }

    /// <summary>
    /// The places in the line before which a row begins (the first row begins at 0 and is not listed): a row ends after a space
    /// or a path separator when possible. A token that cannot fit on one row breaks at the edge.
    /// </summary>
    private static HashSet<int> WrapPoints(string text, int columns, int indent, int continuedIndent)
    {
        var points = new HashSet<int>();
        var start = 0;
        var room = columns;
        var later = columns - continuedIndent;

        while(text.Length - start > room)
        {
            var end = start + room;
            var floor = start == 0 ? Math.Min(indent, end) : start;
            var next = end;

            while(next > floor && !CanBreakAfter(text[next - 1]))
                next--;

            if(next == floor)
                next = end;

            if(char.IsHighSurrogate(text[next - 1]) && char.IsLowSurrogate(text[next]))
                next = next > start + 1 ? next - 1 : next + 1;

            if(next < text.Length)
                points.Add(next);
            start = next;
            room = later;
        }

        return points;
    }

    private static bool CanBreakAfter(char character)
    {
        return character == ' ' || character == '/' || character == '\\';
    }
}