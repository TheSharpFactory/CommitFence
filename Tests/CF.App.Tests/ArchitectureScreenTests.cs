using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using CF.App.Architecture;
using CF.App.Tests.Support;
using CF.App.Tests.Support.Architecture;
using CF.App.Tests.Support.Screens;
using CF.Core.Services;
using Xunit;

namespace CF.App.Tests;

/// <summary>
/// Editing of the repository's module graph on the Architecture screen: the diagram, the list of every direction, the count and
/// the edits that go through the structure service.
/// </summary>
public sealed class ArchitectureScreenTests
{
    /// <summary>
    /// The arrow keys choose a module on the diagram, and stopping and allowing a direction, removing a module and undoing go
    /// through the structure service.
    /// </summary>
    [AvaloniaFact]
    public void KeyboardChoosesOnTheDiagramAndEditsAndUndoFollowTheService()
    {
        using(var shell = new ShellHost())
        {
            shell.Structure.Report = StructureSamples.Own();
            var model = shell.Model.Architecture;

            model.AgainCommand.Execute(null);
            model.Choose("core-review");
            var view = new ArchitectureView { DataContext = model };

            using(var host = new ViewHost(view, 1440, 900))
            {
                FindButton(host, "core-review, layer 4").Focus();
                host.Press(PhysicalKey.ArrowUp);

                Assert.Equal("core-services", model.SelectedName);

                var module = model.SelectedName;
                var direction = new StructureDirection(module, "core-review");

                FindButton(host, "Stop allowing core-review").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                host.Pump();
                Assert.Contains("stop allowing " + direction, shell.Structure.Calls);
                Assert.DoesNotContain(direction, model.Directions);
                view.AllowAnother.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                host.Pump();
                host.Press(PhysicalKey.Enter);
                var added = Assert.Single(CallsStartingWith(shell.Structure.Calls, "allow "));

                Assert.True(HasDirectionCalled(model.Directions, added));

                model.RemoveModuleCommand.Execute(null);
                Assert.True(model.HasUndo);
                Assert.False(HasModuleNamed(model.Report.Modules, module));
                model.UndoCommand.Execute(null);
                Assert.Equal(module, model.SelectedName);
                Assert.True(HasDirectionCalled(model.Directions, added));
            }
        }
    }

    /// <summary>
    /// The diagram numbers its rows from the top, and only the number of the chosen module's row is bold, level with its box.
    /// </summary>
    [AvaloniaFact]
    public void TheDiagramNumbersItsRowsFromTheTopAndOnlyTheChosenModulesNumberIsBold()
    {
        using(var shell = new ShellHost())
        {
            shell.Structure.Report = StructureSamples.Own();
            var model = shell.Model.Architecture;

            model.AgainCommand.Execute(null);
            model.Choose("core-review");
            var view = new ArchitectureView { DataContext = model };

            using(var host = new ViewHost(view, 1440, 900))
            {
                var numbers = host.FindAll<TextBlock>(new LayerNumberIn(view.Diagram).Matches);

                Assert.Equal(LayerNumbers(model.Layers.Rows.Count), TextsOf(numbers));
                var bold = Assert.Single(SemiBold(numbers));

                Assert.Equal("4", bold.Text);
                Assert.Equal(Canvas.GetTop(FindButton(host, "core-review, layer 4")) + 9, Canvas.GetTop(bold));

                model.Choose("core-rules");
                host.Pump();
                numbers = host.FindAll<TextBlock>(new LayerNumberIn(view.Diagram).Matches);
                Assert.Equal("5", Assert.Single(SemiBold(numbers)).Text);
            }
        }
    }

    /// <summary>
    /// Allowing a direction writes it and draws it as an outgoing line, and a refusal to write the file says why and turns
    /// editing off.
    /// </summary>
    [AvaloniaFact]
    public void AllowingADirectionDrawsItAndAWriteRefusalDisablesEditing()
    {
        using(var shell = new ShellHost())
        {
            var own = StructureSamples.Own();
            var reverse = new StructureDirection("core-review", "core-rules");

            shell.Structure.Report = FakeStructureService.Build(own.Modules, DirectionsOtherThan(own.AllowedDirections, reverse));
            var model = shell.Model.Architecture;

            model.AgainCommand.Execute(null);
            model.Choose("core-rules");
            var view = new ArchitectureView { DataContext = model };

            using(var host = new ViewHost(view, 1440, 900))
            {
                Assert.Equal("core-rules", model.SelectedName);

                model.SetDirection("core-rules", "core-review", true);
                host.Pump();
                Assert.Contains("allow core-rules -> core-review", shell.Structure.Calls);
                var layout = new DiagramLayout(new DiagramLayoutParts
                {
                    Layers = model.Layers,
                    Chosen = model.SelectedName,
                    Directions = model.Directions,
                    Viewport = 876
                });

                Assert.True(HasOutgoingLine(layout.Lines, new StructureDirection("core-rules", "core-review")));

                shell.Structure.RefuseWrite = true;
                FindButton(host, "Stop allowing core-review").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                host.Pump();
                Assert.Equal("commitfence.json cannot be written: it is read-only.", model.Banner);
                Assert.False(model.CanEdit);
                Assert.False(view.NewButton.IsEffectivelyEnabled);
            }
        }
    }

    /// <summary>
    /// The list of every direction has a row for each module, layer by layer, marks the chosen one, names the modules each
    /// may use, and the arrow keys, Home and End choose along it.
    /// </summary>
    [AvaloniaFact]
    public void EveryDirectionListsTheModulesByLayerMarksTheChosenOneAndTheArrowKeysChoose()
    {
        using(var shell = new ShellHost())
        {
            shell.Structure.Report = StructureSamples.Own();
            var model = shell.Model.Architecture;

            model.AgainCommand.Execute(null);
            model.Choose("core-review");
            var view = new ArchitectureView { DataContext = model };

            using(var host = new ViewHost(view, 1440, 1000))
            {
                view.Mode.SelectedIndex = 1;
                host.Pump();
                var rows = host.FindAll<Button>(new ControlWithClass("arch-row").Matches);

                Assert.Equal(model.Layers.Order, TagsOf(rows));
                Assert.Equal(LayerNames(model.Layers.Rows.Count), TextsOf(host.FindAll<TextBlock>(new TextStartingWith("Layer ").Matches)));
                var chosen = Assert.Single(RowsWithClass(rows, "chosen"));

                Assert.Equal("core-review", chosen.Tag);
                Assert.Single(TabStops(rows));
                Assert.Equal(rows.Count, host.FindAll<Button>(new VisibleControlInside(view.Every).Matches).Count);

                var rules = Assert.Single(RowsTagged(rows, "core-rules"));

                Assert.Equal("core-rules may use core-structure, core", AutomationProperties.GetName(rules));
                Assert.Equal(new List<string> { "core-rules", "core-structure", "core" }, TextsWithin.Of(rules));
                Assert.StartsWith("Every direction: 28. Each row is a module and the modules it may use.", view.Foot.Text, StringComparison.Ordinal);

                var order = model.Layers.Order.ToList();
                var at = order.IndexOf("core-review");

                FindRow(host, "core-review").Focus();
                host.Press(PhysicalKey.ArrowDown);
                Assert.Equal(order[at + 1], model.SelectedName);
                Assert.True(host.HasFocusWithin(FindRow(host, order[at + 1])));
                host.Press(PhysicalKey.End);
                Assert.Equal(order[order.Count - 1], model.SelectedName);
                host.Press(PhysicalKey.Home);
                Assert.Equal(order[0], model.SelectedName);
            }
        }
    }

    /// <summary>
    /// Choosing another module restyles the rows where they stand, keeping the same controls, while a changed structure builds the
    /// list again.
    /// </summary>
    [AvaloniaFact]
    public void ChoosingAModuleRestylesTheListWhereItStandsAndAChangedStructureRebuildsIt()
    {
        using(var shell = new ShellHost())
        {
            shell.Structure.Report = StructureSamples.Own();
            var model = shell.Model.Architecture;

            model.AgainCommand.Execute(null);
            model.Choose("core-review");
            var view = new ArchitectureView { DataContext = model };

            using(var host = new ViewHost(view, 1440, 1000))
            {
                view.Mode.SelectedIndex = 1;
                host.Pump();
                var before = host.FindAll<Button>(new ControlWithClass("arch-row").Matches);

                FindRow(host, "core-review").Focus();
                host.Press(PhysicalKey.ArrowDown);
                var after = host.FindAll<Button>(new ControlWithClass("arch-row").Matches);

                Assert.Equal(before, after);
                Assert.Equal("core-rules", Assert.Single(RowsWithClass(after, "chosen")).Tag);
                Assert.Equal("core-rules", Assert.Single(TabStops(after)).Tag);
                Assert.True(host.HasFocusWithin(FindRow(host, "core-rules")));
                var tokensOfRules = host.FindAll<Border>(new ModuleToken("core-rules").Matches);

                Assert.NotEmpty(tokensOfRules);
                Assert.False(HasBorderOfHeight(host.FindAll<Border>(new ModuleToken("core-review").Matches), 26));

                model.SetDirection("core-rules", "csharp", true);
                host.Pump();
                Assert.DoesNotContain(FindRow(host, "core-rules"), before);
                Assert.Contains("csharp", TextsWithin.Of(FindRow(host, "core-rules")));
            }
        }
    }

    /// <summary>
    /// A new module can be cancelled, which undoes it, and a structure changed outside is read again, also while a name is being
    /// written.
    /// </summary>
    [AvaloniaFact]
    public void ANewModuleCanBeCancelledAndOutsideChangesAreReadAgain()
    {
        using(var shell = new ShellHost())
        {
            var changes = new ManualChanges();

            using(var model = new ArchitectureViewModel(new ArchitectureParts
            {
                Service = shell.Structure,
                Folder = Samples.Folder(shell.RepositoryPath),
                Changes = changes
            }))
            {
                model.AgainCommand.Execute(null);

                Assert.False(model.HasModules);
                model.NewModuleCommand.Execute(null);
                Assert.Equal("module-1", model.SelectedName);
                Assert.True(model.EditingName);
                model.CancelName();
                Assert.False(model.HasModules);
                Assert.Contains("undo add module-1", shell.Structure.Calls);

                shell.Structure.Report = StructureSamples.Own();
                changes.Raise();
                Assert.Equal(11, model.Report.Modules.Count);
                Assert.Equal("11 modules, 28 allowed directions", model.Count);
                model.NewModuleCommand.Execute(null);
                Assert.Equal("module-12", model.SelectedName);
                model.FinishName("tools");
                Assert.Equal("tools", model.SelectedName);
                Assert.False(model.EditingName);

                model.StartRename();
                shell.Structure.Report = StructureSamples.Own();
                changes.Raise();
                Assert.False(model.EditingName);
                var fallback = model.SelectedName;

                model.FinishName("renamed");
                Assert.Equal(fallback, model.SelectedName);
                Assert.DoesNotContain("rename " + fallback, shell.Structure.Calls);

                shell.Structure.Report = FakeStructureService.Build(model.Report.Modules.Take(3), Array.Empty<StructureDirection>()) with
                {
                    Directions = new StructureDirectionLists(null, null)
                };
                changes.Raise();
                Assert.Equal("3 modules, no directions set: every use is allowed", model.Count);
            }
        }
    }

    /// <summary>
    /// Either direction between two modules can be allowed first, and removing it lets the other be added.
    /// </summary>
    [AvaloniaFact]
    public void EitherDirectionCanBeFirstAndRemovingItLetsTheOtherBeAdded()
    {
        using(var shell = new ShellHost())
        {
            shell.Structure.Report = FakeStructureService.Build(new StructureModuleReport[] { StructureSamples.Module("a", "A"), StructureSamples.Module("b", "B") }, Array.Empty<StructureDirection>());
            var model = shell.Model.Architecture;

            model.AgainCommand.Execute(null);

            Assert.Null(model.DirectionRefusal("a", "b"));
            Assert.Null(model.DirectionRefusal("b", "a"));

            model.SetDirection("a", "b", true);
            Assert.True(model.IsAllowed("a", "b"));
            Assert.NotNull(model.DirectionRefusal("b", "a"));
            model.SetDirection("a", "b", false);
            Assert.Empty(model.Directions);
            model.SetDirection("b", "a", true);
            Assert.True(model.IsAllowed("b", "a"));
        }
    }
    private static List<string> CallsStartingWith(List<string> calls, string start)
    {
        var matches = new List<string>();

        foreach(var call in calls)
        {
            if(call.StartsWith(start, StringComparison.Ordinal))
                matches.Add(call);
        }

        return matches;
    }

    private static bool HasDirectionCalled(IReadOnlyList<StructureDirection> directions, string call)
    {
        foreach(var edge in directions)
        {
            if(string.CompareOrdinal("allow " + edge, call) == 0)
                return true;
        }

        return false;
    }

    private static bool HasModuleNamed(IReadOnlyList<StructureModuleReport> modules, string name)
    {
        foreach(var item in modules)
        {
            if(string.CompareOrdinal(item.Name, name) == 0)
                return true;
        }

        return false;
    }

    private static List<StructureDirection> DirectionsOtherThan(IReadOnlyList<StructureDirection> directions, StructureDirection excluded)
    {
        var others = new List<StructureDirection>();

        foreach(var edge in directions)
        {
            if(edge != excluded)
                others.Add(edge);
        }

        return others;
    }

    private static bool HasOutgoingLine(IReadOnlyList<DiagramLine> lines, StructureDirection direction)
    {
        foreach(var line in lines)
        {
            if(line.Kind == DiagramLineKind.Outgoing && line.Direction == direction)
                return true;
        }

        return false;
    }

    private static List<string> LayerNumbers(int count)
    {
        var numbers = new List<string>();

        for(var i = 0; i < count; i++)
        {
            numbers.Add((i + 1).ToString(CultureInfo.InvariantCulture));
        }

        return numbers;
    }

    private static List<string> LayerNames(int count)
    {
        var names = new List<string>();

        for(var i = 0; i < count; i++)
        {
            names.Add($"Layer {i + 1}");
        }

        return names;
    }

    private static List<string> TextsOf(IReadOnlyList<TextBlock> blocks)
    {
        var texts = new List<string>();

        foreach(var block in blocks)
        {
            texts.Add(block.Text);
        }

        return texts;
    }

    private static List<TextBlock> SemiBold(IReadOnlyList<TextBlock> blocks)
    {
        var bold = new List<TextBlock>();

        foreach(var block in blocks)
        {
            if(block.FontWeight == FontWeight.SemiBold)
                bold.Add(block);
        }

        return bold;
    }

    private static List<string> TagsOf(IReadOnlyList<Button> rows)
    {
        var tags = new List<string>();

        foreach(var row in rows)
        {
            tags.Add((string)row.Tag);
        }

        return tags;
    }

    private static List<Button> RowsWithClass(IReadOnlyList<Button> rows, string styleClass)
    {
        var matches = new List<Button>();

        foreach(var row in rows)
        {
            if(row.Classes.Contains(styleClass))
                matches.Add(row);
        }

        return matches;
    }

    private static List<Button> TabStops(IReadOnlyList<Button> rows)
    {
        var stops = new List<Button>();

        foreach(var row in rows)
        {
            if(row.IsTabStop)
                stops.Add(row);
        }

        return stops;
    }

    private static List<Button> RowsTagged(IReadOnlyList<Button> rows, string name)
    {
        var matches = new List<Button>();

        foreach(var row in rows)
        {
            if(string.CompareOrdinal((string)row.Tag, name) == 0)
                matches.Add(row);
        }

        return matches;
    }

    private static bool HasBorderOfHeight(IReadOnlyList<Border> borders, double height)
    {
        foreach(var border in borders)
        {
            if(border.Height == height)
                return true;
        }

        return false;
    }

    private static Button FindRow(ViewHost host, string name)
    {
        return Assert.IsType<Button>(host.Find<Button>(new ModuleRowTagged(name).Matches));
    }

    private static Button FindButton(ViewHost host, string name)
    {
        return Assert.IsType<Button>(host.Find<Button>(new VisibleControlNamed(name).Matches));
    }
}