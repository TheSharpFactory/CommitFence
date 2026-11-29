using System;
using System.Collections.Generic;
using CF.App.Architecture;

namespace CF.App.Tests.Support;

/// <summary>Checks a placed diagram: no two lines touch or run on one another, none passes through a module, all is inside the canvas.</summary>
internal static class RouteCheck
{
    private static double Epsilon { get; } = .01;

    /// <summary>The first defect found, or an empty string.</summary>
    public static string Problem(DiagramLayout layout)
    {
        var lines = SegmentsOfEveryLine(layout);
        var crossing = FirstMeeting(lines);

        if(crossing.Length > 0)
            return crossing;

        foreach(var line in layout.Lines)
        {
            if(LeavesTheCanvas(line, layout))
                return "a line leaves the canvas";
        }

        foreach(var box in layout.Boxes.Values)
        {
            if(box.X < 0 || box.Right > layout.Width || box.Y < 0 || box.Bottom > layout.Height)
                return $"{box.Name} leaves the canvas";

            if(AnyPassesThrough(lines, box))
                return $"a line passes through {box.Name}";
        }

        return string.Empty;
    }

    private static List<List<DiagramRun>> SegmentsOfEveryLine(DiagramLayout layout)
    {
        var lines = new List<List<DiagramRun>>();

        foreach(var line in layout.Lines)
        {
            lines.Add(Segments(line.Points));
        }

        return lines;
    }

    private static List<DiagramRun> Segments(IReadOnlyList<DiagramPoint> points)
    {
        var segments = new List<DiagramRun>();

        for(var i = 0; i < points.Count - 1; i++)
        {
            if(points[i] != points[i + 1])
                segments.Add(new DiagramRun(points[i], points[i + 1]));
        }

        return segments;
    }

    private static string FirstMeeting(List<List<DiagramRun>> lines)
    {
        for(var i = 0; i < lines.Count; i++)
        {
            for(var j = i + 1; j < lines.Count; j++)
            {
                var problem = Between(lines[i], lines[j]);

                if(problem != null)
                    return $"lines {i} and {j}: {problem}";
            }
        }

        return string.Empty;
    }

    private static string Between(List<DiagramRun> first, List<DiagramRun> second)
    {
        foreach(var a in first)
        {
            foreach(var b in second)
            {
                var upright = Upright(a);

                if(upright == Upright(b))
                {
                    if(Overlap(a, b, upright))
                        return "overlap";

                    continue;
                }

                var vertical = upright ? a : b;
                var horizontal = upright ? b : a;

                if(Within(vertical.From.X, horizontal.From.X, horizontal.To.X) && Within(horizontal.From.Y, vertical.From.Y, vertical.To.Y))
                    return "cross";
            }
        }

        return null;
    }

    private static bool LeavesTheCanvas(DiagramLine line, DiagramLayout layout)
    {
        foreach(var point in line.Points)
        {
            if(!double.IsFinite(point.X) || !double.IsFinite(point.Y))
                return true;

            if(point.X < 0 || point.X > layout.Width || point.Y < 0 || point.Y > layout.Height)
                return true;
        }

        return false;
    }

    private static bool AnyPassesThrough(List<List<DiagramRun>> lines, ModuleBox box)
    {
        foreach(var line in lines)
        {
            foreach(var segment in line)
            {
                if(Through(segment, box))
                    return true;
            }
        }

        return false;
    }

    private static bool Upright(DiagramRun segment)
    {
        return Math.Abs(segment.From.X - segment.To.X) < Epsilon;
    }

    private static bool Within(double value, double one, double other)
    {
        return value >= Math.Min(one, other) - Epsilon && value <= Math.Max(one, other) + Epsilon;
    }

    private static bool Overlap(DiagramRun a, DiagramRun b, bool upright)
    {
        var across = upright ? Math.Abs(a.From.X - b.From.X) : Math.Abs(a.From.Y - b.From.Y);

        if(across >= 4)
            return false;

        return Math.Min(High(a, upright), High(b, upright)) - Math.Max(Low(a, upright), Low(b, upright)) > 1;
    }

    private static double Low(DiagramRun segment, bool upright)
    {
        if(upright)
            return Math.Min(segment.From.Y, segment.To.Y);

        return Math.Min(segment.From.X, segment.To.X);
    }

    private static double High(DiagramRun segment, bool upright)
    {
        if(upright)
            return Math.Max(segment.From.Y, segment.To.Y);

        return Math.Max(segment.From.X, segment.To.X);
    }

    private static bool Through(DiagramRun segment, ModuleBox box)
    {
        var left = box.X + 1;
        var right = box.Right - 1;
        var top = box.Y + 1;
        var bottom = box.Bottom - 1;

        if(Upright(segment))
            return segment.From.X > left && segment.From.X < right && Math.Max(segment.From.Y, segment.To.Y) > top && Math.Min(segment.From.Y, segment.To.Y) < bottom;

        return segment.From.Y > top && segment.From.Y < bottom && Math.Max(segment.From.X, segment.To.X) > left && Math.Min(segment.From.X, segment.To.X) < right;
    }
}