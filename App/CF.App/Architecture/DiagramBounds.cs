using System;
using System.Collections.Generic;

namespace CF.App.Architecture;

/// <summary>The outer edges needed to fit the diagram's boxes and lines.</summary>
internal sealed class DiagramBounds
{
    private DiagramBounds(double left, double top, double right, double bottom)
    {
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }

    public double Left { get; }

    public double Top { get; }

    public double Right { get; }

    public double Bottom { get; }

    public static DiagramBounds Enclose(List<DiagramPoint> points)
    {
        if(points.Count == 0)
            return new DiagramBounds(0, 0, 0, 0);

        var left = points[0].X;
        var top = points[0].Y;
        var right = left;
        var bottom = top;

        foreach(var point in points)
        {
            left = Math.Min(left, point.X);
            top = Math.Min(top, point.Y);
            right = Math.Max(right, point.X);
            bottom = Math.Max(bottom, point.Y);
        }

        return new DiagramBounds(left, top, right, bottom);
    }
}