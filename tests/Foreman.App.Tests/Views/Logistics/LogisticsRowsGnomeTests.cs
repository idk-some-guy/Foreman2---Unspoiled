using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Canvas;
using Foreman.App.Canvas.Elements;
using Foreman.App.Tests.support;
using Foreman.App.Views.Inspector;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.Kit.Platform;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Nodes;
using System;
using Point = System.Drawing.Point;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Views.Logistics {
    public sealed class LogisticsRowsGnomeTests {
        private sealed class Rig : IDisposable {
            private readonly ShellFixture shell = ShellFixture.Open();

            public Rig() {
                shell.Graph.SeedLogisticsDefaults(shell.Window.DataCache!, "transport-belt", "inserter", "pump", TransportKind.Pipeline);
                ManualTaskScheduler.Defer(shell.Graph);
            }

            public MainWindow Window => shell.Window;
            private GraphViewer Viewer => shell.Window.GraphCanvas.Viewer;
            private Foreman.DataCaching.DataCache Cache => shell.Window.DataCache!;

            public void Pump() {
                Dispatcher.UIThread.RunJobs();
                Window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
            }

            public InputInserterRow InserterRow() {
                IProductionGraphEditor editor = Viewer.Session.Editor;
                NodeId id = InserterNodes.Create(editor, Cache, "pipe-to-ground", "assembling-machine-2", new Point(0, 0));
                var plate = new ItemQualityPair(Cache.Items["iron-plate"], Cache.DefaultQuality!);
                editor.SetInputInserter(id, plate, InserterNodes.FastInserter);
                InserterNodes.Solve(shell.Graph, InserterNodes.Domain(Viewer.Session, id), 8);
                Viewer.SetSelection([Viewer.NodeElementDictionary[id]]);
                Pump();
                RecipeSegmentView view = Window.Inspector.FindControl<RecipeSegmentView>("RecipeSegment")!;
                InputInserterRow row = view.InserterRows[0];
                row.Mode.SelectedIndex = 1;
                Pump();
                return row;
            }

            public LinkSegmentView Link() {
                var plate = new ItemQualityPair(Cache.Items["iron-plate"], Cache.DefaultQuality!);
                IProductionGraphEditor editor = Viewer.Session.Editor;
                NodeId supplier = editor.CreateSupplierNode(plate, new Point(0, 300));
                NodeId consumer = editor.CreateRecipeNode(new RecipeQualityPair(Cache.Recipes["inserter"], Cache.DefaultQuality!), new Point(0, -300));
                LinkId id = editor.CreateLink(supplier, consumer, plate);
                LinkElement link = Viewer.LinkElementDictionary[id];
                Viewer.Session.TryGetDomainLink(id, out NodeLink? domain);
                domain!.ThroughputPerSec = 3;
                domain.SupplierNode.SolveState = NodeSolveState.Current;
                domain.ConsumerNode.SolveState = NodeSolveState.Current;
                shell.Graph.RecomputeLogistics();
                Viewer.SelectLink(link, additive: false);
                Pump();
                LinkSegmentView view = Window.Inspector.FindControl<LinkSegmentView>("LinkSegment")!;
                view.ModeSegmented.SelectedIndex = 1;
                Pump();
                return view;
            }

            public void Dispose() => shell.Dispose();
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, 57)]
        [InlineData(UiChrome.Gnome, 100)]
        public void TheInserterAndLaneFixedSteppersTotalTheChromeWidth(UiChrome chrome, double total) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = new Rig();

            InputInserterRow inserter = rig.InserterRow();
            Assert.Equal(total, inserter.Stepper.Bounds.Width, 0.5);

            LinkSegmentView link = rig.Link();
            Assert.Equal(total, link.CountStepper.Bounds.Width, 0.5);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, 72)]
        [InlineData(UiChrome.Gnome, 100)]
        public void TheCargoRateStepperTotalsTheChromeWidth(UiChrome chrome, double total) {
            using var scope = ChromeScope.Open(chrome);

            Assert.Equal(total, new SiloCargoBlock().RateStepper.Width);
        }

        [AvaloniaFact]
        public void TheMacSteppersKeepTheirBuiltWidths() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            using var rig = new Rig();

            Assert.Equal(double.NaN, rig.InserterRow().Stepper.Width);
            Assert.Equal(double.NaN, rig.Link().CountStepper.Width);
            Assert.Equal(72, new SiloCargoBlock().RateStepper.Width);
        }

        [AvaloniaFact]
        public void TheGnomeInserterRowWrapsTheStepperBelowTheSegmentedControl() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            using var rig = new Rig();
            InputInserterRow row = rig.InserterRow();

            double segmentedY = row.Mode.TranslatePoint(default, row.ModeRow)!.Value.Y;
            double stepperY = row.Stepper.TranslatePoint(default, row.ModeRow)!.Value.Y;

            Assert.True(stepperY >= segmentedY + row.Mode.Bounds.Height + 5, $"stepper at {stepperY}, segmented at {segmentedY}");
            Assert.Equal(row.Mode.TranslatePoint(default, row.ModeRow)!.Value.X, row.Stepper.TranslatePoint(default, row.ModeRow)!.Value.X, 0.5);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void LinuxRevertRowChordIsGoneButTheRevertButtonsStay(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = new Rig();
            InputInserterRow row = rig.InserterRow();
            Assert.True(row.ViewModel.IsOverridden);

            foreach (KeyModifiers modifiers in new[] { KeyModifiers.Control, KeyModifiers.Meta })
                CanvasKeys.KeyDownOn(row.ChoiceGrid, Key.Back, modifiers);
            Assert.True(row.ViewModel.IsOverridden);

            Assert.Equal((20d, 20d), (row.Revert.Bounds.Width, row.Revert.Bounds.Height));
            row.Revert.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            rig.Pump();
            Assert.False(row.ViewModel.IsOverridden);
        }

        [AvaloniaFact]
        public void TheMacCommandBackspaceStillRevertsAnInserterAndALink() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            using var rig = new Rig();
            InputInserterRow row = rig.InserterRow();
            Assert.True(row.ViewModel.IsOverridden);

            CanvasKeys.KeyDownOn(row.ChoiceGrid, Key.Back, KeyModifiers.Meta);

            Assert.False(row.ViewModel.IsOverridden);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void TheShowLinkButtonAndPickGridsAreUnchanged(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            using var rig = new Rig();
            LinkSegmentView link = rig.Link();

            Assert.Equal("Show Link", link.ShowLinkButton.Content);
            Assert.NotEmpty(link.EntityGrid.Slots);
            Assert.All(link.GetVisualDescendants().OfType<Button>().Where(b => b.Content is string), b => Assert.DoesNotContain("_", (string)b.Content!));
        }
    }
}
