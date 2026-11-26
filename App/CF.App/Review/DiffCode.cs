using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using CF.App.Rules.Page.Code;

namespace CF.App.Review;

/// <summary>The horizontally scrolling, selectable code column of the diff.</summary>
internal sealed class DiffCode : SelectableTextBlock
{
    public static readonly StyledProperty<IReadOnlyList<FixDiffLine>?> LinesProperty =
        AvaloniaProperty.Register<DiffCode, IReadOnlyList<FixDiffLine>?>(nameof(Lines));

    static DiffCode()
    {
        LinesProperty.Changed.AddClassHandler<DiffCode>((code, _) => code.Fill());
    }

    public DiffCode()
    {
        ActualThemeVariantChanged += (_, _) => Fill();
    }

    public IReadOnlyList<FixDiffLine>? Lines
    {
        get { return GetValue(LinesProperty); }
        set { SetValue(LinesProperty, value); }
    }

    private void Fill()
    {
        if(Inlines == null)
            return;

        Inlines.Clear();
        var lines = Lines ?? [];
        for(var index = 0; index < lines.Count; index++)
        {
            if(index > 0)
                Inlines.Add(new LineBreak());

            var line = lines[index];
            var at = 0;
            foreach(var segment in line.Parts)
            {
                var text = segment.Text.AsSpan();
                var markStart = Math.Clamp(line.MarkStart - at, 0, text.Length);
                var markEnd = Math.Clamp(line.MarkStart + line.MarkLength - at, markStart, text.Length);
                AddRun(text[..markStart], segment.BrushName);
                AddRun(text[markStart..markEnd], "ink");
                AddRun(text[markEnd..], segment.BrushName);
                at += text.Length;
            }
        }
    }

    private void AddRun(ReadOnlySpan<char> text, string? brush)
    {
        if(text.IsEmpty)
            return;

        var run = new Run(text.ToString());
        if(brush != null)
            run.Foreground = ThemeBrushes.Find(this, brush);

        Inlines!.Add(run);
    }
}
