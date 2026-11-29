using System;
using System.Collections.Generic;
using System.Linq;
using CF.App.Architecture;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Architecture;
using CF.Core.Collections;
using CF.Core.Ports;
using CF.Core.Services;
using CF.Core.Texts;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// The layout of the repository's module graph: where the boxes of the modules stand and how the lines between them are routed.
/// </summary>
public sealed class ArchitectureLayoutTests
{
    private static readonly RandomSetShape[] _randomSetShapes = new RandomSetShape[]
    {
        new RandomSetShape { Count = 11, Density = .3, Sets = 4, Viewport = 876 },
        new RandomSetShape { Count = 30, Density = .12, Sets = 2, Viewport = 876 },
        new RandomSetShape { Count = 60, Density = .08, Sets = 1, Viewport = 876 },
        new RandomSetShape { Count = 2, Density = 0, Sets = 6, Viewport = 400 },
        new RandomSetShape { Count = 3, Density = .1, Sets = 6, Viewport = 520 },
        new RandomSetShape { Count = 6, Density = .4, Sets = 8, Viewport = 420 }
    };

    /// <summary>
    /// Random sets of modules, with and without a broken direction, are routed without crossing lines, overlapping boxes or
    /// leaving the canvas, and the same set is drawn the same way twice.
    /// </summary>
    [Fact]
    public void RandomModuleSetsAreRoutedWithoutCrossingOverlapOrLeavingTheCanvas()
    {
        var drawings = 0;
        var lines = 0;

        foreach(var shape in _randomSetShapes)
        {
            for(var seed = 1; seed <= shape.Sets; seed++)
            {
                var random = new Random((seed * 7919) + shape.Count);
                var report = RandomSet(shape.Count, shape.Density, random);
                var layers = new ModuleLayers(report);

                foreach(var module in report.Modules)
                {
                    var others = ModulesNotAllowedFrom(report, module.Name);
                    var breaches = new List<StructureBreach> { null };

                    if(others.Count > 0)
                    {
                        var target = others[random.Next(others.Count)].Name;

                        breaches.Add(Breach(module.Name, target));
                        breaches.Add(Breach(target, module.Name));
                    }

                    foreach(var breach in breaches)
                    {
                        var layout = new DiagramLayout(new DiagramLayoutParts
                        {
                            Layers = layers,
                            Chosen = module.Name,
                            Directions = report.AllowedDirections,
                            Breach = breach,
                            Viewport = shape.Viewport
                        });

                        Assert.Equal(string.Empty, RouteCheck.Problem(layout));
                        var again = new DiagramLayout(new DiagramLayoutParts
                        {
                            Layers = layers,
                            Chosen = module.Name,
                            Directions = report.AllowedDirections,
                            Breach = breach,
                            Viewport = shape.Viewport
                        });

                        Assert.Equal(layout.Boxes.Values, again.Boxes.Values);
                        Assert.Equal(PointsOf(layout), PointsOf(again));
                        drawings++;
                        lines += layout.Lines.Count;
                    }
                }
            }
        }

        Assert.True(drawings > 300);
        Assert.True(lines > 1000);
    }

    /// <summary>
    /// Modules that may use each other share a row, the list's foot says so, and every direction between them is drawn whichever
    /// of them is chosen.
    /// </summary>
    [Fact]
    public void ModulesThatMayUseEachOtherShareARowAndEveryDirectionBetweenThemIsDrawn()
    {
        var edges = new List<StructureDirection>();

        foreach(var pair in TextPieces.PiecesOf("a>b b>a b>c c>a c>d e>a e>b", ' '))
        {
            var ends = TextPieces.PiecesOf(pair, '>');

            edges.Add(new StructureDirection(ends[0], ends[1]));
        }

        var report = FakeStructureService.Build(ModulesNamed(new List<string> { "a", "b", "c", "d", "e" }), edges);
        var layers = new ModuleLayers(report);

        Assert.Equal(new List<string> { "a", "b", "c" }, Assert.Single(RowsOfLength(layers, 3)).Order().ToList());
        var foot = ListFoot.Text(layers, edges.Count, Array.Empty<StructureBreach>());

        Assert.DoesNotContain("only modules in the layers after its own", foot, StringComparison.Ordinal);
        Assert.Contains("a, b and c may use each other: they share a layer.", foot, StringComparison.Ordinal);

        foreach(var chosen in new List<string> { "a", "b", "c" })
        {
            foreach(var breach in new List<StructureBreach> { null, Breach(chosen, "d") })
            {
                var layout = new DiagramLayout(new DiagramLayoutParts
                {
                    Layers = layers,
                    Chosen = chosen,
                    Directions = edges,
                    Breach = breach,
                    Viewport = 876
                });

                Assert.Equal(string.Empty, RouteCheck.Problem(layout));
                var drawn = DirectionsDrawn(layout);

                Assert.Equal(SortedByText(DirectionsOf(edges, chosen)), SortedByText(drawn));
            }
        }
    }

    /// <summary>
    /// Boxes of very unequal widths stay inside the canvas at every width and whichever is chosen.
    /// </summary>
    [Fact]
    public void BoxesOfVeryUnequalWidthsStayInsideTheCanvas()
    {
        var wide = new string('w', 27);
        var report = FakeStructureService.Build(ModulesNamed(new List<string> { wide, "ab" }), Array.Empty<StructureDirection>());
        var layers = new ModuleLayers(report);

        foreach(var viewport in new List<double> { 400, 340, 876 })
        {
            foreach(var chosen in new List<string> { wide, "ab" })
            {
                var layout = new DiagramLayout(new DiagramLayoutParts
                {
                    Layers = layers,
                    Chosen = chosen,
                    Directions = Array.Empty<StructureDirection>(),
                    Breach = null,
                    Viewport = viewport
                });

                Assert.Equal(string.Empty, RouteCheck.Problem(layout));

                foreach(var box in layout.Boxes.Values)
                {
                    Assert.InRange(box.X, 0, layout.Width - box.Width);
                }
            }
        }
    }

    /// <summary>
    /// CommitFence's own modules stand above the modules they use, and each row keeps the same order whichever module is chosen
    /// and whether a broken direction is drawn or not.
    /// </summary>
    [Fact]
    public void CommitFenceModulesStandAboveWhatTheyUseInTheSameOrderWhicheverIsChosen()
    {
        var report = StructureSamples.Own();

        Assert.Equal(11, report.Modules.Count);
        Assert.Equal(28, report.AllowedDirections.Count);
        var layers = new ModuleLayers(report);
        var breach = Breach("core-rules", "core-review");
        var rowsOf = new List<List<List<string>>>();

        foreach(var module in report.Modules)
        {
            foreach(var drawn in new List<StructureBreach> { null, breach })
            {
                var layout = new DiagramLayout(new DiagramLayoutParts
                {
                    Layers = layers,
                    Chosen = module.Name,
                    Directions = report.AllowedDirections,
                    Breach = drawn,
                    Viewport = 876
                });

                foreach(var edge in report.AllowedDirections)
                {
                    Assert.True(layers.Level[edge.From] > layers.Level[edge.To]);
                    Assert.True(layout.Boxes[edge.From].Bottom < layout.Boxes[edge.To].Y);
                }

                rowsOf.Add(RowsLeftToRight(layers, layout));
            }
        }

        foreach(var rows in rowsOf)
        {
            Assert.Equal(CopiesOfRows(layers), rows);
        }
    }

    /// <summary>
    /// Thirty modules fit the canvas of a wide window, with or without a scrollbar, and no two boxes of a row overlap.
    /// </summary>
    [Fact]
    public void ThirtyModulesStayWithinTheCanvasAndNeverOverlap()
    {
        var report = StructureSamples.Large();

        foreach(var viewport in new List<double> { 848, 818 })
        {
            var diagram = new DiagramLayout(new DiagramLayoutParts
            {
                Layers = new ModuleLayers(report),
                Chosen = "invoicing-app",
                Directions = report.AllowedDirections,
                Breach = null,
                Viewport = viewport
            });

            Assert.True(diagram.Width <= viewport, "Thirty modules fit the canvas of a 1440 window, with or without a scrollbar.");
            var boxes = diagram.Boxes.Values.ToList();

            Assert.Equal(30, boxes.Count);

            for(var i = 0; i < boxes.Count; i++)
            {
                var box = boxes[i];

                Assert.InRange(box.X, 0, diagram.Width - box.Width);
                Assert.InRange(box.Y, 0, diagram.Height - DiagramLayout.BoxHeight);
                Assert.False(OverlapsALaterBox(boxes, i));
            }
        }
    }

    // Forward directions, a few that go back (so some modules may use each other), and names from one letter to thirty.
    private static StructureReport RandomSet(int count, double density, Random random)
    {
        var names = new List<string>();

        for(var i = 0; i < count; i++)
        {
            var name = RandomName(i, random);

            if(!names.Contains(name))
                names.Add(name);
        }

        var directions = new List<StructureDirection>();

        for(var i = 0; i < names.Count; i++)
        {
            for(var j = i + 1; j < names.Count; j++)
            {
                if(random.NextDouble() < density)
                    directions.Add(new StructureDirection(names[i], names[j]));

                if(random.NextDouble() < density / 4)
                    directions.Add(new StructureDirection(names[j], names[i]));
            }
        }

        return FakeStructureService.Build(ModulesNamed(names), directions);
    }

    private static string RandomName(int index, Random random)
    {
        if(index % 4 == 0)
            return $"m{index}-{new string('x', 20 + random.Next(9))}";

        if(index % 4 == 1)
            return "m";

        return $"m{index}-{new string('x', random.Next(10))}";
    }

    private static List<StructureModuleReport> ModulesNamed(List<string> names)
    {
        var modules = new List<StructureModuleReport>();

        foreach(var name in names)
        {
            modules.Add(StructureSamples.Module(name, name));
        }

        return modules;
    }

    private static List<StructureModuleReport> ModulesNotAllowedFrom(StructureReport report, string name)
    {
        var others = new List<StructureModuleReport>();

        foreach(var other in report.Modules)
        {
            if(string.CompareOrdinal(other.Name, name) != 0 && !report.AllowedDirections.Contains(new StructureDirection(name, other.Name)))
                others.Add(other);
        }

        return others;
    }

    private static List<DiagramPoint> PointsOf(DiagramLayout layout)
    {
        var points = new List<DiagramPoint>();

        foreach(var line in layout.Lines)
        {
            points.AddRange(line.Points);
        }

        return points;
    }

    private static List<IReadOnlyList<string>> RowsOfLength(ModuleLayers layers, int length)
    {
        var rows = new List<IReadOnlyList<string>>();

        foreach(var row in layers.Rows)
        {
            if(row.Count == length)
                rows.Add(row);
        }

        return rows;
    }

    private static List<StructureDirection> DirectionsDrawn(DiagramLayout layout)
    {
        var drawn = new List<StructureDirection>();

        foreach(var line in layout.Lines)
        {
            if(line.Kind != DiagramLineKind.Breach)
                drawn.Add(line.Direction);
        }

        return drawn;
    }

    private static List<StructureDirection> DirectionsOf(List<StructureDirection> edges, string module)
    {
        var touching = new List<StructureDirection>();

        foreach(var edge in edges)
        {
            if(string.CompareOrdinal(edge.From, module) == 0 || string.CompareOrdinal(edge.To, module) == 0)
                touching.Add(edge);
        }

        return touching;
    }

    private static List<StructureDirection> SortedByText(List<StructureDirection> directions)
    {
        var sorted = new List<StructureDirection>(directions);

        StableSort.Sort(sorted, CompareByText);

        return sorted;
    }

    private static int CompareByText(StructureDirection left, StructureDirection right)
    {
        return string.CompareOrdinal(left.ToString(), right.ToString());
    }

    private static List<List<string>> RowsLeftToRight(ModuleLayers layers, DiagramLayout layout)
    {
        var leftToRight = new BoxesLeftToRight(layout.Boxes);
        var rows = new List<List<string>>();

        foreach(var row in layers.Rows)
        {
            var names = new List<string>(row);

            StableSort.Sort(names, leftToRight.Compare);
            rows.Add(names);
        }

        return rows;
    }

    private static List<List<string>> CopiesOfRows(ModuleLayers layers)
    {
        var rows = new List<List<string>>();

        foreach(var row in layers.Rows)
        {
            rows.Add(row.ToList());
        }

        return rows;
    }

    private static bool OverlapsALaterBox(List<ModuleBox> boxes, int index)
    {
        var box = boxes[index];

        for(var i = index + 1; i < boxes.Count; i++)
        {
            var other = boxes[i];

            if(box.Row == other.Row && box.X < other.Right && other.X < box.Right)
                return true;
        }

        return false;
    }

    private static StructureBreach Breach(string fromModule, string toModule)
    {
        return new StructureBreach
        {
            FromModule = fromModule,
            ToModule = toModule,
            Member = "A.B",
            UsedType = "C",
            File = "src/a.cs",
            Line = 1
        };
    }
}