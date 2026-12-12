using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Platform;
using Xunit;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// The contrast of the pixels drawn for a control against the colour behind them, by the WCAG formula.
/// </summary>
internal static class DrawnContrast
{
    /// <summary>
    /// The highest contrast, by the WCAG formula, between a pixel of the frame drawn under the control and the colour behind it: the
    /// core of its glyphs, where the anti-aliasing does not reach.
    /// </summary>
    public static double HighestContrast(ViewHost window, Control words, Color background)
    {
        window.Pump();
        using(var stale = window.Window.CaptureRenderedFrame())
        {
            window.Pump();
        }

        using(var frame = window.Window.CaptureRenderedFrame())
        {
            using(var buffer = frame.Lock())
            {
                var scale = buffer.Size.Width / window.Window.Bounds.Width;
                var at = words.TranslatePoint(new Point(0, 0), window.Window);
                var bytes = new byte[buffer.RowBytes * buffer.Size.Height];
                var bgra = buffer.Format == PixelFormat.Bgra8888;
                var behind = Luminance(background);
                var best = 1.0;

                Assert.True(at.HasValue);
                Marshal.Copy(buffer.Address, bytes, 0, bytes.Length);
                for(var y = (int)(at.Value.Y * scale); y < (int)((at.Value.Y + words.Bounds.Height) * scale); y++)
                {
                    for(var x = (int)(at.Value.X * scale); x < (int)((at.Value.X + words.Bounds.Width) * scale); x++)
                    {
                        var i = (y * buffer.RowBytes) + (x * 4);
                        var pixel = bgra ? Color.FromRgb(bytes[i + 2], bytes[i + 1], bytes[i]) : Color.FromRgb(bytes[i], bytes[i + 1], bytes[i + 2]);
                        var shown = Luminance(pixel);

                        best = Math.Max(best, (Math.Max(shown, behind) + 0.05) / (Math.Min(shown, behind) + 0.05));
                    }
                }

                return best;
            }
        }
    }

    private static double Luminance(Color color)
    {
        return (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));
    }

    private static double Linear(byte channel)
    {
        var value = channel / 255.0;

        return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}