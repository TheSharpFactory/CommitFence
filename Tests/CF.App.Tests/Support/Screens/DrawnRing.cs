using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Platform;
using Xunit;

namespace CF.App.Tests.Support.Screens;

/// <summary>
/// The focus ring as the frame draws it: the line of focus runs 2 to 4 outside the edge of the control, so a pixel 3 outside the
/// edge, at a quarter, the middle and three quarters of each side, is the colour of focus when the ring is drawn whole.
/// </summary>
internal static class DrawnRing
{
    private static double LineMiddle { get; } = 3;

    private static int Tolerance { get; } = 24;

    /// <summary>
    /// Every sampled pixel of the line around the control is the colour of focus: the ring runs along each side, not only at the
    /// corners.
    /// </summary>
    public static void AssertWhole(ViewHost window, Control control, Color focus)
    {
        var missed = MissedPoints(window, control, focus);

        Assert.True(missed.Count == 0, "the ring is not drawn at " + string.Join("; ", missed));
    }

    /// <summary>
    /// The sampled points of the line where the frame shows another colour than focus, each with the colour found there.
    /// </summary>
    public static List<string> MissedPoints(ViewHost window, Control control, Color focus)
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
                var bytes = new byte[buffer.RowBytes * buffer.Size.Height];
                var scale = buffer.Size.Width / window.Window.Bounds.Width;
                var missed = new List<string>();

                Marshal.Copy(buffer.Address, bytes, 0, bytes.Length);
                foreach(var across in SamplePoints(window, control, scale))
                {
                    if(!AnyNear(buffer, bytes, across, focus))
                        missed.Add(string.Format(CultureInfo.InvariantCulture, "({0:0.#}, {1:0.#}) {2}", across[1].X / scale, across[1].Y / scale, PixelAt(buffer, bytes, across[1])));
                }

                return missed;
            }
        }
    }

    /// <summary>
    /// For each place on a side, three points of the frame across the line: half a pixel inside its middle, its middle and half a pixel outside,
    /// so that a ring laid at a fraction of a pixel is still found on its line.
    /// </summary>
    private static List<Point[]> SamplePoints(ViewHost window, Control control, double scale)
    {
        var at = control.TranslatePoint(new Point(0, 0), window.Window);

        Assert.True(at.HasValue);

        var left = at.Value.X;
        var top = at.Value.Y;
        var right = left + control.Bounds.Width;
        var bottom = top + control.Bounds.Height;
        var points = new List<Point[]>();

        foreach(var share in new double[] { 0.25, 0.5, 0.75 })
        {
            var x = left + (control.Bounds.Width * share);
            var y = top + (control.Bounds.Height * share);

            points.Add(Across(new Point(x, top), new Vector(0, -1), scale));
            points.Add(Across(new Point(x, bottom), new Vector(0, 1), scale));
            points.Add(Across(new Point(left, y), new Vector(-1, 0), scale));
            points.Add(Across(new Point(right, y), new Vector(1, 0), scale));
        }

        return points;
    }

    private static Point[] Across(Point edge, Vector outward, double scale)
    {
        var points = new Point[3];

        for(var i = 0; i < points.Length; i++)
        {
            points[i] = (edge + (outward * (LineMiddle - 0.5 + (i * 0.5)))) * scale;
        }

        return points;
    }

    private static bool AnyNear(ILockedFramebuffer buffer, byte[] bytes, Point[] across, Color focus)
    {
        foreach(var point in across)
        {
            if(IsNear(PixelAt(buffer, bytes, point), focus))
                return true;
        }

        return false;
    }

    private static Color PixelAt(ILockedFramebuffer buffer, byte[] bytes, Point point)
    {
        var x = (int)Math.Floor(point.X);
        var y = (int)Math.Floor(point.Y);
        var i = (y * buffer.RowBytes) + (x * 4);

        if(buffer.Format == PixelFormat.Bgra8888)
            return Color.FromRgb(bytes[i + 2], bytes[i + 1], bytes[i]);

        return Color.FromRgb(bytes[i], bytes[i + 1], bytes[i + 2]);
    }

    private static bool IsNear(Color pixel, Color focus)
    {
        return Math.Abs(pixel.R - focus.R) <= Tolerance && Math.Abs(pixel.G - focus.G) <= Tolerance && Math.Abs(pixel.B - focus.B) <= Tolerance;
    }
}