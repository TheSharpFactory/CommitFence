using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Styling;
using CF.App.Rules.Page.Code;

namespace CF.App.Settings;

/// <summary>
/// A text with two marks in it, as the release notes and the sentence under the strictness table write them: what stands between
/// two ** is bold (weight 600, ink), and what stands between two backticks is code (the strong code type, ink). Everything else is
/// in the style the block is given. A path in code breaks after a separator.
/// </summary>
internal sealed class MarkedText : TextBlock
{
    private static string BoldMark { get; } = "**";
    private static char CodeMark { get; } = '`';

    public static readonly StyledProperty<string> MarkedProperty = AvaloniaProperty.Register<MarkedText, string>(nameof(Marked), string.Empty);

    static MarkedText()
    {
        MarkedProperty.Changed.AddClassHandler<MarkedText>(OnMarkedChanged);
    }

    public MarkedText()
    {
        TextWrapping = TextWrapping.Wrap;
        ActualThemeVariantChanged += OnThemeVariantChanged;
    }

    public string Marked
    {
        get
        {
            return GetValue(MarkedProperty);
        }
        set
        {
            SetValue(MarkedProperty, value);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Rebuild();
    }

    private static void OnMarkedChanged(MarkedText text, AvaloniaPropertyChangedEventArgs e)
    {
        text.Rebuild();
    }

    private void OnThemeVariantChanged(object sender, EventArgs e)
    {
        Rebuild();
    }

    private void Rebuild()
    {
        if(Inlines != null)
            Inlines.Clear();

        if(Inlines == null)
            return;

        var style = CodeStyle();
        var bold = false;
        var isCode = false;
        var text = Marked;
        var span = text.AsSpan();
        var start = 0;

        for(var i = 0; i < span.Length; i++)
        {
            var boldMark = string.CompareOrdinal(text, i, BoldMark, 0, BoldMark.Length) == 0;

            if(!boldMark && span[i] != CodeMark)
                continue;

            AddRun(span.Slice(start, i - start), bold, isCode, style);
            if(boldMark)
            {
                bold = !bold;
                i++;
            }
            else
            {
                isCode = !isCode;
            }

            start = i + 1;
        }

        AddRun(span.Slice(start), bold, isCode, style);
    }

    private void AddRun(ReadOnlySpan<char> text, bool bold, bool isCode, MarkedRunStyle style)
    {
        if(text.Length == 0 || Inlines == null)
            return;

        var value = text.ToString();
        var run = new Run(isCode ? Parts.PathBreaks.After(value) : value);

        if(bold || isCode)
        {
            run.FontWeight = FontWeight.SemiBold;
            run.Foreground = style.Ink;
        }

        if(isCode)
        {
            if(style.Family != null)
                run.FontFamily = style.Family;

            if(style.Size.HasValue)
                run.FontSize = style.Size.Value;
        }

        Inlines.Add(run);
    }

    /// <summary>
    /// The family and the size of the design's <c>code-strong</c> style, read from where the style is defined.
    /// </summary>
    private MarkedRunStyle CodeStyle()
    {
        var ink = ThemeBrushes.Find(this, "ink");

        if(!ResourceNodeExtensions.TryFindResource(this, "code-strong", out var found))
            return new MarkedRunStyle(null, null, ink);

        var theme = found as ControlTheme;

        if(theme == null)
            return new MarkedRunStyle(null, null, ink);

        var family = (FontFamily)null;
        var size = (double?)null;

        foreach(var item in theme.Setters)
        {
            if(!(item is Setter setter))
                continue;

            if(setter.Property == FontFamilyProperty && setter.Value is FontFamily setFamily)
            {
                family = setFamily;
            }
            else if(setter.Property == FontSizeProperty && setter.Value is double setSize)
            {
                size = setSize;
            }
        }

        return new MarkedRunStyle(family, size, ink);
    }
}