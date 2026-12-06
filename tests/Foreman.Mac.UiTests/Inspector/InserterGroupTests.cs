using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Mac.Canvas;
using Foreman.Mac.Canvas.Elements;
using Foreman.Mac.Kit.Composites;
using Foreman.Mac.Kit.Controls;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.ViewModels;
using Foreman.Mac.Views.Inspector;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Nodes;
using Foreman.Models.Research;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Foreman.Mac.UiTests.Inspector {
    public class InserterGroupTests {
        private const string Footnote = "Inserter counts are estimates. They use chest-to-chest speed, and picking up from a belt can be slower.";

        private sealed class Rig : IDisposable {
            private readonly ShellFixture shell;

            private Rig(ShellFixture shell) => this.shell = shell;

            public MainWindow Window => shell.Window;
            public GraphViewer Viewer => shell.Window.GraphCanvas.Viewer;
            public ProductionGraph Graph => shell.Graph;
            public DataCache Cache => shell.Window.DataCache!;
            public ManualTaskScheduler Worker => shell.SolveWorker;
            public IProductionGraphEditor Editor => Viewer.Session.Editor;
            public RecipeSegmentView View => Window.Inspector.FindControl<RecipeSegmentView>("RecipeSegment")!;

            public static Rig Open() {
                ShellFixture shell = ShellFixture.Open();
                shell.Graph.SeedLogisticsDefaults(shell.Window.DataCache!, "transport-belt", "inserter", "pump", TransportKind.Pipeline);
                ManualTaskScheduler.Defer(shell.Graph);
                return new Rig(shell);
            }

            public ItemQualityPair Pair(string item) => new(Cache.Items[item], Cache.DefaultQuality!);

            public NodeId Node(string recipe, string assembler) => InserterNodes.Create(Editor, Cache, recipe, assembler, new Point(0, 0));

            public RecipeNode Domain(NodeId id) => InserterNodes.Domain(Viewer.Session, id);

            public void Solve(NodeId id, double buildings) {
                InserterNodes.Solve(Graph, Domain(id), buildings);
                Dispatcher.UIThread.RunJobs();
                Window.UpdateLayout();
            }

            public RecipeSegmentView Select(NodeId id) {
                Viewer.SetSelection([Viewer.NodeElementDictionary[id]]);
                Dispatcher.UIThread.RunJobs();
                Window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                return View;
            }

            public void Recompute() {
                Graph.RecomputeLogistics();
                Dispatcher.UIThread.RunJobs();
                Window.UpdateLayout();
            }

            public void Dispose() => shell.Dispose();
        }

        private static string Text(StatePanel panel) => panel.Headline + "|" + panel.Sentence;

        private static InputInserterRow Row(RecipeSegmentView view, int index = 0) => view.InserterRows[index];

        private static (NodeId Id, ItemQualityPair Plate) Fast(Rig rig, string recipe = "pipe", string assembler = "assembling-machine-3") {
            NodeId id = rig.Node(recipe, assembler);
            ItemQualityPair plate = rig.Pair("iron-plate");
            rig.Editor.SetInputInserter(id, plate, InserterNodes.FastInserter);
            return (id, plate);
        }

        [AvaloniaFact]
        public void InserterGroup_Layout() {
            using Rig rig = Rig.Open();
            (NodeId id, _) = Fast(rig, "pipe-to-ground", "assembling-machine-2");
            rig.Solve(id, 8);
            RecipeSegmentView view = rig.Select(id);

            string[] headers = [.. view.GetVisualDescendants().OfType<InspectorGroup>().Select(g => g.Header?.ToString() ?? "")];
            Assert.Equal("Inserters", headers[^1]);
            Assert.Equal("Beacon", headers[^2]);
            Assert.True(view.InserterGroup.IsExpanded);
            Assert.Equal(2, view.InserterRows.Count);
            Assert.Equal(["Iron plate", "Pipe"], view.InserterRows.Select(r => r.HeadingName.Text));
            Assert.Equal(Footnote, view.InserterFootnote.Text);
            Assert.True(view.InserterFootnote.IsVisible);
            Assert.Equal("Inserter", Row(view).InserterRow.Label);
            Assert.Equal("Per machine", Row(view).ModeRow.Label);
            Assert.False(Row(view).Stepper.IsVisible);

            Row(view).Mode.SelectedIndex = 1;
            Assert.True(Row(view).Stepper.IsVisible);
            Assert.Equal(1, Row(view).Stepper.Minimum);
            Assert.Equal(99, Row(view).Stepper.Maximum);
            Assert.Equal(Math.Max(1, rig.Graph.Logistics.For(rig.Domain(id), rig.Pair("iron-plate"))!.PerMachine), Row(view).Stepper.Value);
        }

        [AvaloniaFact]
        public void InserterGroup_Layout_FluidsAndNoItemInput() {
            using Rig rig = Rig.Open();
            NodeId plastic = rig.Node("plastic-bar", "assembling-machine-3");
            rig.Solve(plastic, 8);
            RecipeSegmentView view = rig.Select(plastic);
            Assert.Equal(["Coal"], view.InserterRows.Select(r => r.HeadingName.Text));

            NodeId sulfur = rig.Node("sulfur", "assembling-machine-3");
            rig.Solve(sulfur, 8);
            view = rig.Select(sulfur);
            Assert.False(view.InserterGroup.IsVisible);
            Assert.Empty(view.InserterRows);
        }

        [AvaloniaFact]
        public void InserterGroup_Counts() {
            using Rig rig = Rig.Open();
            (NodeId id, ItemQualityPair plate) = Fast(rig);
            rig.Solve(id, 8);
            RecipeSegmentView view = rig.Select(id);
            Assert.Equal("1 per machine, 8 in total.", Row(view).ModeRow.Note);
            Assert.Equal("Iron plate", Row(view).HeadingName.Text);
            Assert.Equal("20/s in", Row(view).HeadingRate.Text);
            Assert.Equal("Fast inserter · 2.5/s each\nGraph default: Inserter", Row(view).InserterRow.Note);

            using Rig limited = Rig.Open();
            (NodeId limitedId, ItemQualityPair limitedPlate) = Fast(limited, "pipe-to-ground", "assembling-machine-2");
            limited.Editor.SetInputFixedInserters(limitedId, limitedPlate, 2);
            limited.Solve(limitedId, 8);
            RecipeSegmentView limitedView = limited.Select(limitedId);
            Assert.Equal("2 per machine, 24 in total.", Row(limitedView).ModeRow.Note);
        }

        [AvaloniaFact]
        public void InserterGroup_Limited() {
            using Rig rig = Rig.Open();
            (NodeId id, ItemQualityPair plate) = Fast(rig, "pipe-to-ground", "assembling-machine-2");
            rig.Editor.SetInputFixedInserters(id, plate, 2);
            rig.Solve(id, 8);
            RecipeSegmentView view = rig.Select(id);
            InputInserterRow row = Row(view);

            Assert.True(row.LimitedRow.IsVisible);
            Assert.Equal("Inserter-limited.", row.LimitedLabel.Text);
            Assert.Equal("Two inserters carry 5/s per machine, below the 7.5/s this input needs, so the node needs 12 buildings instead of 8.", row.LimitedSentence.Text);
            Avalonia.Media.Color accent = ((Avalonia.Media.ISolidColorBrush)row.LimitedLabel.Foreground!).Color;
            Assert.Equal(Foreman.Mac.Canvas.KitSkia.TokenBridge.Current.AccentText, new SkiaSharp.SKColor(accent.R, accent.G, accent.B, accent.A));
            Assert.Equal(Avalonia.Media.FontWeight.SemiBold, row.LimitedLabel.FontWeight);
            Assert.Null(row.ModeRow.Error);

            rig.Editor.SetInputFixedInserters(id, plate, 3);
            rig.Solve(id, 8);
            Assert.False(Row(rig.View).LimitedRow.IsVisible);
            Assert.Equal("3 per machine, 24 in total.", Row(rig.View).ModeRow.Note);
        }

        [AvaloniaFact]
        public void InserterGroup_StackedCap() {
            using Rig rig = Rig.Open();
            NodeId id = rig.Node("pipe", "assembling-machine-3");
            ItemQualityPair plate = rig.Pair("iron-plate");
            rig.Editor.SetInputInserter(id, plate, "bulk-inserter");
            var bulk = (InserterPrototype)rig.Cache.Inserters["bulk-inserter"];
            int savedCap = bulk.MaxBeltStackSize;
            bulk.MaxBeltStackSize = 4;
            try {
                AssertStackedCap(rig, id, plate);
            } finally {
                bulk.MaxBeltStackSize = savedCap;
            }
        }

        private static void AssertStackedCap(Rig rig, NodeId id, ItemQualityPair plate) {
            NodeId supplier = rig.Editor.CreateSupplierNode(plate, new Point(0, 300));
            LinkId link = rig.Editor.CreateLink(supplier, id, plate);
            rig.Editor.SetLinkStacked(link, true);
            rig.Graph.Research = rig.Graph.Research.WithValue(ResearchField.BeltStackBonus, 3).WithValue(ResearchField.BulkInserterCapacityBonus, 4);
            rig.Solve(id, 8);
            RecipeSegmentView view = rig.Select(id);

            Assert.EndsWith(" The stacked belt limits each swing to 4.", Row(view).ModeRow.Note);
        }

        [AvaloniaFact]
        public void InserterGroup_OverConstrained() {
            using Rig rig = Rig.Open();
            (NodeId id, ItemQualityPair plate) = Fast(rig, "pipe-to-ground", "assembling-machine-2");
            RecipeNodeController controller = InserterNodes.Controller(rig.Editor, id);
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(8);
            rig.Editor.SetInputFixedInserters(id, plate, 2);
            RecipeNode domain = rig.Domain(id);
            domain.SetSolvedRate(8 / domain.FactoryRate());
            domain.SolveState = NodeSolveState.Current;
            rig.Recompute();
            RecipeSegmentView view = rig.Select(id);

            Assert.Equal("Two inserters carry 5/s per machine, but this node’s fixed buildings need 7.5/s. Add inserters, or set either to Auto.", Row(view).ModeRow.Error);
            Assert.False(Row(view).LimitedRow.IsVisible);
            Avalonia.Controls.Shapes.Path glyph = Row(view).ModeRow.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single(p => p.Name == "PART_ErrorGlyph");
            Avalonia.Application.Current!.TryGetResource("Kit.Glyph.Node.Short.12", null, out object? shortGlyph);
            Assert.Same(shortGlyph, glyph.Data);
            Assert.True(domain.IsInserterShort);

            controller.SetRateType(RateType.Auto);
            rig.Solve(id, 8);
            Assert.Null(Row(rig.View).ModeRow.Error);
        }

        [AvaloniaFact]
        public void InserterGroup_Edits() {
            using Rig rig = Rig.Open();
            NodeId id = rig.Node("pipe", "assembling-machine-3");
            ItemQualityPair plate = rig.Pair("iron-plate");
            rig.Solve(id, 8);
            RecipeSegmentView view = rig.Select(id);
            InputInserterRow row = Row(view);
            RecipeNode domain = rig.Domain(id);
            int before = rig.Worker.Pending;

            row.ViewModel.PickInserter(row.ViewModel.InserterCells.Single(c => c.Name == "Fast inserter"));
            Assert.Equal("fast-inserter", domain.GetInputLogistics(plate).Inserter!.Name);
            Assert.Equal(before, rig.Worker.Pending);
            Assert.Equal("Fast inserter · 2.5/s each\nGraph default: Inserter", row.InserterRow.Note);
            Assert.True(row.InserterRow.IsEmphasized);

            row.Mode.SelectedIndex = 1;
            Assert.Equal(before + 1, rig.Worker.Pending);
            Assert.Equal(1, domain.GetInputLogistics(plate).FixedInserters);
            row.Stepper.Value = 3;
            Assert.Equal(before + 2, rig.Worker.Pending);
            Assert.Equal(3, domain.GetInputLogistics(plate).FixedInserters);
            row.Stepper.Value = 4;
            Assert.Equal(before + 3, rig.Worker.Pending);
            row.Mode.SelectedIndex = 0;
            Assert.Null(domain.GetInputLogistics(plate).FixedInserters);

            row.ViewModel.RevertCommand.Execute(null);
            Assert.Null(domain.GetInputLogistics(plate).Inserter);
            Assert.False(row.InserterRow.IsEmphasized);

            row.ViewModel.PickInserter(row.ViewModel.InserterCells.Single(c => c.Name == "Inserter"));
            Assert.Null(domain.GetInputLogistics(plate).Inserter);
        }

        [AvaloniaFact]
        public void InserterGroup_NoData() {
            using Rig rig = Rig.Open();
            NodeId id = rig.Node("pipe", "assembling-machine-3");
            rig.Solve(id, 8);
            RecipeSegmentView view = rig.Select(id);

            DataCache cache = rig.Cache;
            PropertyInfo version = typeof(DataCache).GetProperty(nameof(DataCache.Version))!;
            PropertyInfo name = typeof(DataCache).GetProperty(nameof(DataCache.PresetName))!;
            object? oldVersion = version.GetValue(cache), oldName = name.GetValue(cache);
            try {
                version.SetValue(cache, 1);
                name.SetValue(cache, "Vanilla Old");
                rig.Recompute();
                Assert.True(view.InserterNoDataPanel.IsVisible);
                Assert.Equal("No inserter data in this preset|“Vanilla Old” was made by an older version of Foreman. Update it from Factorio in Settings > Presets to count inserters.", Text(view.InserterNoDataPanel));
                Assert.Equal("Open Presets…", Assert.IsType<Button>(Assert.Single(view.InserterNoDataPanel.Buttons!.Items)).Content);
                Assert.All(view.InserterRows, r => Assert.False(r.IsVisible));
                Assert.False(view.InserterFootnote.IsVisible);
            } finally {
                version.SetValue(cache, oldVersion);
                name.SetValue(cache, oldName);
            }

            Dictionary<string, IInserter> store = InspectorTestSupport.Store(cache).Inserters;
            KeyValuePair<string, IInserter>[] saved = [.. store];
            try {
                store.Clear();
                rig.Recompute();
                Assert.False(view.InserterNoDataPanel.IsVisible);
                Assert.True(view.InserterFootnote.IsVisible);
                Assert.Equal("No inserter in this preset.", Row(view).InserterRow.Error);
                Assert.Equal("None", Row(view).ValueLineText.Text);
            } finally {
                foreach ((string key, IInserter inserter) in saved)
                    store[key] = inserter;
            }
        }

        [AvaloniaFact]
        public void InserterGroup_Keyboard() {
            using Rig rig = Rig.Open();
            (NodeId id, ItemQualityPair plate) = Fast(rig);
            rig.Editor.SetInputFixedInserters(id, plate, 1);
            rig.Solve(id, 8);
            RecipeSegmentView view = rig.Select(id);
            InputInserterRow row = Row(view);

            (string Name, Control Landmark)[] landmarks = [("Grid", row.ChoiceGrid), ("Mode", row.Mode), ("Stepper", row.Stepper)];
            var order = new List<string>();
            foreach (InputElement stop in row.GetVisualDescendants().OfType<InputElement>().Where(c => c.Focusable && KeyboardNavigation.GetIsTabStop(c) && c.IsEffectivelyEnabled && c.IsEffectivelyVisible)) {
                string? stopName = landmarks.FirstOrDefault(l => ReferenceEquals(l.Landmark, stop) || l.Landmark.IsVisualAncestorOf(stop)).Name;
                if (stopName is not null && !order.Contains(stopName))
                    order.Add(stopName);
            }
            Assert.Equal(["Grid", "Mode", "Stepper"], order);
        }

        [AvaloniaFact]
        public void VoiceOver_Inserters() {
            using Rig rig = Rig.Open();
            (NodeId id, ItemQualityPair plate) = Fast(rig, "pipe-to-ground", "assembling-machine-2");
            rig.Editor.SetInputFixedInserters(id, plate, 2);
            rig.Solve(id, 8);
            RecipeSegmentView view = rig.Select(id);
            InputInserterRow row = Row(view);

            Assert.Equal("Inserters for Iron plate", AutomationProperties.GetName(row));
            Assert.Equal("Inserter for Iron plate", AutomationProperties.GetName(row.ChoiceGrid));
            Assert.Equal("Inserters per machine for Iron plate", AutomationProperties.GetName(row.Mode));
            Assert.Equal("Inserters per machine for Iron plate", AutomationProperties.GetName(row.Stepper));
            Assert.Equal("2", Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(row.Stepper).GetProvider<Avalonia.Automation.Provider.IValueProvider>()?.Value);
            string help = AutomationProperties.GetHelpText(row.Mode)!;
            Assert.StartsWith("Inserter-limited. Two inserters carry", help);
            Assert.EndsWith("2 per machine, 24 in total.", help);
            Assert.Equal(help, AutomationProperties.GetHelpText(row.Stepper));
            Assert.Equal("Use graph default inserter", AutomationProperties.GetName(row.Revert));
        }
    }
}
