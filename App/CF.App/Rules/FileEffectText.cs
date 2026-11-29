using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using CF.App.Rules.Page;
using CF.App.Rules.Page.Code;

namespace CF.App.Rules;

/// <summary>Fits a rule's other effects on one line, shortening paths in the middle.</summary>
internal sealed class FileEffectText : TextBlock
{
    private static double PathSize { get; } = 12;

    public static readonly StyledProperty<IReadOnlyList<FileEffectScope>> ScopesProperty =
        AvaloniaProperty.Register<FileEffectText, IReadOnlyList<FileEffectScope>>(nameof(Scopes), Array.Empty<FileEffectScope>());

    static FileEffectText()
    {
        AffectsMeasure<FileEffectText>(ScopesProperty);
    }

    public IReadOnlyList<FileEffectScope> Scopes
    {
        get { return GetValue(ScopesProperty); }
        set { SetValue(ScopesProperty, value); }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Inlines.Clear();
        var family = this.TryFindResource("code-font", out var resource) && resource is FontFamily code ? code : FontFamily;
        var body = new TextWidth(new Typeface(FontFamily), FontSize);
        var mono = new TextWidth(new Typeface(family), PathSize);
        var labels = LabelsOf(Scopes);
        var room = Math.Max(0, availableSize.Width - WidthOf(labels, body) - WidthOfSuffixes(Scopes, body));
        var remaining = CountPatterns(Scopes);

        for(var i = 0; i < Scopes.Count; i++)
        {
            Inlines.Add(new Run(labels[i]));

            var path = Scopes[i].Pattern;

            if(path == null)
                continue;

            var cut = ValueShortening.CutMiddle(path, room / remaining, mono.Of);

            room = Math.Max(0, room - mono.Of(cut));
            remaining--;
            Inlines.Add(new Run(cut) { FontFamily = family, FontSize = PathSize, Foreground = ThemeBrushes.Find(this, "ink") });

            if(Scopes[i].Suffix.Length > 0)
                Inlines.Add(new Run(Scopes[i].Suffix));
        }

        return base.MeasureOverride(availableSize);
    }

    private static List<string> LabelsOf(IReadOnlyList<FileEffectScope> scopes)
    {
        var labels = new List<string>();

        for(var i = 0; i < scopes.Count; i++)
        {
            labels.Add(LabelOf(scopes[i], i));
        }

        return labels;
    }

    private static string LabelOf(FileEffectScope scope, int index)
    {
        if(index == 0)
            return scope.Text;

        return ", " + char.ToLowerInvariant(scope.Text[0]) + scope.Text.AsSpan(1).ToString();
    }

    private static double WidthOf(List<string> labels, TextWidth width)
    {
        var total = 0.0;

        foreach(var label in labels)
        {
            total += width.Of(label);
        }

        return total;
    }

    private static double WidthOfSuffixes(IReadOnlyList<FileEffectScope> scopes, TextWidth width)
    {
        var total = 0.0;

        foreach(var scope in scopes)
        {
            total += width.Of(scope.Suffix);
        }

        return total;
    }

    private static int CountPatterns(IReadOnlyList<FileEffectScope> scopes)
    {
        var count = 0;

        foreach(var scope in scopes)
        {
            if(scope.Pattern != null)
                count++;
        }

        return count;
    }
}