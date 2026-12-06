using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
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
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.Models.Research;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using SkiaSharp;
using System.Reflection;
using Xunit;

namespace Foreman.Mac.UiTests.Inspector {
    public class LinkInspectorTests {
        private sealed class Rig : IDisposable {
            private readonly ShellFixture shell;

            private Rig(ShellFixture shell) => this.shell = shell;

            public MainWindow Window => shell.Window;
            public GraphViewer Viewer => shell.Window.GraphCanvas.Viewer;
            public ProductionGraph Graph => shell.Graph;
            public DataCache Cache => shell.Window.DataCache!;
            public ManualTaskScheduler Worker => shell.SolveWorker;
            public LinkSegmentView View => Window.Inspector.FindControl<LinkSegmentView>("LinkSegment")!;

            public static Rig Open() {
                ShellFixture shell = ShellFixture.Open();
                shell.Graph.SeedLogisticsDefaults(shell.Window.DataCache!, "transport-belt", null, "pump", TransportKind.Pipeline);
                ManualTaskScheduler.Defer(shell.Graph);
                return new Rig(shell);
            }

            public ItemQualityPair Pair(string item) => new(Cache.Items[item], Cache.DefaultQuality!);

            public LinkElement Link(string item, string consumerRecipe, double ratePerSec, Point at = default) {
                ItemQualityPair pair = Pair(item);
                NodeId supplier = Viewer.Session.Editor.CreateSupplierNode(pair, new Point(at.X, at.Y + 300));
                NodeId consumer = Viewer.Session.Editor.CreateRecipeNode(new RecipeQualityPair(Cache.Recipes[consumerRecipe], Cache.DefaultQuality!), new Point(at.X, at.Y - 300));
                return LinkBetween(supplier, consumer, pair, ratePerSec);
            }

            public LinkElement FluidLink(string fluid, double ratePerSec) {
                ItemQualityPair pair = Pair(fluid);
                NodeId supplier = Viewer.Session.Editor.CreateSupplierNode(pair, new Point(0, 300));
                NodeId consumer = Viewer.Session.Editor.CreateConsumerNode(pair, new Point(0, -300));
                return LinkBetween(supplier, consumer, pair, ratePerSec);
            }

            public LinkElement LinkBetween(NodeId supplier, NodeId consumer, ItemQualityPair pair, double ratePerSec) {
                LinkId id = Viewer.Session.Editor.CreateLink(supplier, consumer, pair);
                LinkElement link = Viewer.LinkElementDictionary[id];
                Rate(link, ratePerSec);
                return link;
            }

            public NodeLink Domain(LinkElement link) {
                Viewer.Session.TryGetDomainLink(link.ViewModel.Id, out NodeLink? domain);
                return domain!;
            }

            public void Rate(LinkElement link, double ratePerSec) {
                NodeLink domain = Domain(link);
                domain.ThroughputPerSec = ratePerSec;
                domain.SupplierNode.SolveState = NodeSolveState.Current;
                domain.ConsumerNode.SolveState = NodeSolveState.Current;
                Graph.RecomputeLogistics();
                Dispatcher.UIThread.RunJobs();
            }

            public LinkElement Select(LinkElement link) {
                Viewer.SelectLink(link, additive: false);
                Dispatcher.UIThread.RunJobs();
                Window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                return link;
            }

            public Network Network(NetworkKind kind) {
                Graph.NetworkFigures = NetworkInspectorRig.Figures();
                return Graph.CreateNetwork(kind, null);
            }

            public NodeId NetworkNode(Network network, int row) => Viewer.Session.Editor.CreateNetworkNode(network.Id, new Point(0, 300 * row));

            public LinkElement Load(NodeId node, string item, double ratePerSec, int row) {
                ItemQualityPair pair = Pair(item);
                NodeId supplier = Viewer.Session.Editor.CreateSupplierNode(pair, new Point(-400, 300 * row));
                return LinkBetween(supplier, node, pair, ratePerSec);
            }

            public LinkElement Unload(NodeId node, string item, double ratePerSec, double wantedPerSec, int row) {
                ItemQualityPair pair = Pair(item);
                NodeId consumer = Viewer.Session.Editor.CreateConsumerNode(pair, new Point(400, 300 * row));
                LinkElement link = LinkBetween(node, consumer, pair, ratePerSec);
                BaseNodeController controller = Viewer.Session.Editor.RequestNodeController(consumer)!;
                controller.SetRateType(RateType.Manual);
                controller.SetDesiredSetValue(wantedPerSec);
                Recompute();
                return link;
            }

            public void Recompute() {
                Graph.RecomputeLogistics();
                Dispatcher.UIThread.RunJobs();
                Window.UpdateLayout();
            }

            public void Paint() {
                using SKSurface surface = SKSurface.Create(new SKImageInfo(900, 700));
                Viewer.Paint(surface.Canvas);
            }

            public void Dispose() => shell.Dispose();
        }

        private static void Click(Button button) {
            button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }


        private static void ClickControl(Avalonia.Controls.Window window, Control control) {
            AnimationClock.UntilReflowsSettled(window);
            Avalonia.Point center = new(control.Bounds.Width / 2, control.Bounds.Height / 2);
            Avalonia.Point screen = Avalonia.VisualExtensions.TranslatePoint(control, center, window) ?? center;
            window.MouseDown(screen, MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(screen, MouseButton.Left, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
        }

        private static PickCell CellFor(Control window, Foreman.Mac.Kit.Composites.PickGrid grid, string name) {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            return grid.GetVisualDescendants().OfType<PickCell>().Single(c => c.AccessibleName == name);
        }

        [AvaloniaFact]
        public void LinkInspector_Edits_ThroughTheGrid() {
            using Rig rig = Rig.Open();
            LinkElement link = rig.Select(rig.Link("iron-plate", "iron-gear-wheel", 30));
            LinkSegmentView view = rig.View;
            PickCell cell = CellFor(rig.Window, view.EntityGrid, "Express transport belt");
            ClickControl(rig.Window, cell);
            Assert.Equal("express-transport-belt", rig.Domain(link).Belt!.Name);
            Assert.Equal(2, view.EntityGrid.SelectedIndex);
        }

        [AvaloniaFact]
        public void LinkInspector_ManyBelts_UsePopUp() {
            using Rig rig = Rig.Open();
            LinkElement link = rig.Select(rig.Link("iron-plate", "iron-gear-wheel", 30));
            Dictionary<string, IBelt> store = InspectorTestSupport.Store(rig.Cache).Belts;
            string[] added = [.. Enumerable.Range(0, 7).Select(i => "extra-belt-" + i)];
            try {
                foreach (string name in added)
                    store[name] = new BeltPrototype(rig.Cache, name, "Extra belt " + name[^1], 100 + name[^1]);
                rig.Recompute();
                LinkSegmentView view = rig.View;
                Assert.True(view.EntityPopUp.IsVisible);
                Assert.Empty(view.EntityGrid.Slots);
                Assert.Equal(store.Count, view.EntityPopUp.Items.Count);
                Assert.True(store.Count > 9);
                Assert.Equal("Fast transport belt", view.EntityPopUp.Items[1]);
                view.EntityPopUp.Command!.Execute("Fast transport belt");
                Assert.Equal("fast-transport-belt", rig.Domain(link).Belt!.Name);
            } finally {
                foreach (string name in added)
                    store.Remove(name);
            }
        }

        [AvaloniaFact]
        public void LinkInspector_ShowLink_PansToThePartner() {
            using Rig rig = Rig.Open();
            LinkElement near = rig.Link("iron-plate", "iron-gear-wheel", 3);
            LinkElement far = rig.Link("copper-plate", "copper-cable", 3, new Point(9000, 0));
            rig.Window.GraphCanvas.Viewport.SetSize(900, 700);
            Assert.False(rig.Window.GraphCanvas.Viewport.VisibleGraphBounds.IntersectsWith(far.CalculatedBounds));
            rig.Window.GraphCanvas.ShowLink(far.ViewModel.Id);
            AnimationClock.Settle(600);
            Assert.True(rig.Window.GraphCanvas.Viewport.VisibleGraphBounds.IntersectsWith(far.CalculatedBounds));
            Assert.Same(far, Assert.Single(rig.Viewer.SelectedLinks));
            Assert.NotSame(near, far);
        }

        [AvaloniaFact]
        public void LinkInspector_Escape_AfterClickingANode_ReturnsToTheNode() {
            using Rig rig = Rig.Open();
            LinkElement link = rig.Link("iron-plate", "iron-gear-wheel", 3);
            GraphCanvasControl canvas = rig.Window.GraphCanvas;
            rig.Window.Activate();
            canvas.Focus(NavigationMethod.Tab);
            canvas.FocusNode(link.SupplierElement!);
            CanvasKeys.KeyDownOnCanvas(canvas, Key.Tab, KeyModifiers.Alt);
            CanvasKeys.KeyDownOnCanvas(canvas, Key.Return);
            Assert.True(rig.View.KindSegmented.IsKeyboardFocusWithin);

            BaseNodeElement other = link.ConsumerElement!;
            other.RequestStateUpdate();
            other.PrePaint();
            Avalonia.Point at = canvas.Viewport.GraphToScreen(other.Location);
            Avalonia.Point inWindow = Avalonia.VisualExtensions.TranslatePoint(canvas, at, rig.Window)!.Value;
            rig.Window.MouseDown(inWindow, MouseButton.Left, RawInputModifiers.None);
            rig.Window.MouseUp(inWindow, MouseButton.Left, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(other, rig.Viewer.SelectedNodes);

            Assert.True(rig.Window.Inspector.FocusFirstControl());
            CanvasKeys.KeyDownOn(rig.Window.Inspector, Key.Escape);
            Assert.True(canvas.IsFocused);
            Assert.Null(canvas.FocusedLink);
            Assert.Same(other, canvas.FocusedNode);
        }

        [AvaloniaFact]
        public void LinkInspector_Escape_AfterShowLink_ReturnsToThePartner() {
            using Rig rig = Rig.Open();
            LinkElement plate = rig.Link("iron-plate", "inserter", 3);
            NodeId gearSupplier = rig.Viewer.Session.Editor.CreateSupplierNode(rig.Pair("iron-gear-wheel"), new Point(200, 300));
            LinkElement gear = rig.LinkBetween(gearSupplier, plate.ViewModel.ConsumerId, rig.Pair("iron-gear-wheel"), 3);
            GraphCanvasControl canvas = rig.Window.GraphCanvas;
            rig.Window.Activate();
            canvas.Focus(NavigationMethod.Tab);
            canvas.FocusNode(plate.SupplierElement!);
            CanvasKeys.KeyDownOnCanvas(canvas, Key.Tab, KeyModifiers.Alt);
            CanvasKeys.KeyDownOnCanvas(canvas, Key.Return);
            LinkSegmentView view = rig.View;
            Assert.True(view.KindSegmented.IsKeyboardFocusWithin);

            Click(view.ShowLinkButton);
            Assert.Same(gear, Assert.Single(rig.Viewer.SelectedLinks));
            Assert.True(view.KindSegmented.IsKeyboardFocusWithin);
            CanvasKeys.KeyDownOn(view.KindSegmented, Key.Escape);
            Assert.True(canvas.IsFocused);
            Assert.Same(gear, canvas.FocusedLink);
        }

        private static string Text(StatePanel panel) => panel.Headline + "|" + panel.Sentence;

        [AvaloniaFact]
        public void LinkInspector_Layout() {
            using Rig rig = Rig.Open();
            LinkElement link = rig.Select(rig.Link("iron-plate", "iron-gear-wheel", 30));
            LinkSegmentView view = rig.View;

            Assert.Equal(InspectorSegment.Link, rig.Window.ViewModel.Inspector.Segment);
            Assert.True(rig.Window.Inspector.IsVisible);
            Assert.NotNull(rig.Window.Inspector.FindControl<Image>("IdentityIcon")!.Source);
            Assert.Equal("Iron plate", rig.Window.Inspector.FindControl<TextBlock>("IdentityName")!.Text);
            Assert.Equal("Link · Iron plate → Iron gear wheel", rig.Window.Inspector.FindControl<TextBlock>("IdentitySubtitle")!.Text);

            string[] groups = [.. view.GetVisualDescendants().OfType<InspectorGroup>().Where(g => g.IsEffectivelyVisible).Select(g => (string)g.Header!)];
            Assert.Equal(["Link", "Transport", "Belts"], groups);
            Assert.Equal("30/s", view.RateValue.Text);

            Assert.Equal(["Belt", "Train", "Bots"], view.KindSegmented.Items);
            Assert.Equal(0, view.KindSegmented.SelectedIndex);

            string[] beltNames = [.. rig.Cache.Belts.Values.OrderBy(b => b.ItemsPerSecond).ThenBy(b => b.Name, StringComparer.Ordinal).Select(b => b.FriendlyName)];
            Assert.Equal(beltNames, view.EntityGrid.Slots.Select(s => s.Name));
            Assert.Equal("Transport belt", view.EntityGrid.Slots[0].Name);
            Assert.Equal(0, view.EntityGrid.SelectedIndex);
            Assert.True(view.OptionsRow.IsVisible);
            Assert.Equal("Options", view.OptionsRow.Label);
            Assert.Equal("Stacked", view.StackedBox.Content);
            Assert.Equal("Own belt", view.OwnBeltBox.Content);

            Assert.False(view.CountRow.IsVisible);
            view.ModeSegmented.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            Assert.True(view.CountRow.IsVisible);
            Assert.Equal("Lanes", view.CountRow.Label);
            Assert.Equal(4, view.CountStepper.Value);

            LinkElement fluid = rig.Select(rig.FluidLink("water", 1800));
            Assert.Equal(["Pipeline", "Pumped"], rig.View.KindSegmented.Items);
            Assert.False(rig.View.OptionsRow.IsVisible);
            Assert.False(rig.View.ModeRow.IsVisible);
            Assert.NotSame(link, fluid);
        }

        [AvaloniaFact]
        public void LinkInspector_Edits() {
            using Rig rig = Rig.Open();
            LinkElement link = rig.Select(rig.Link("iron-plate", "iron-gear-wheel", 30));
            LinkSegmentView view = rig.View;
            NodeLink domain = rig.Domain(link);
            int before = rig.Worker.Pending;
            rig.Paint();
            Assert.Equal("2 belts", link.Pill.Text);

            view.KindSegmented.SelectedIndex = 1;
            Assert.Equal(TransportKind.Train, domain.Transport);
            view.KindSegmented.SelectedIndex = 0;
            Assert.Null(domain.Transport);

            view.ViewModel!.PickBelt(view.ViewModel.BeltCells[1]);
            Assert.Equal("fast-transport-belt", domain.Belt!.Name);
            rig.Paint();
            Assert.Equal("1 belt", link.Pill.Text);
            view.StackedBox.IsChecked = true;
            Assert.True(domain.Stacked);
            view.OwnBeltBox.IsChecked = true;
            Assert.True(domain.OwnBelt);
            Assert.Equal(before, rig.Worker.Pending);

            view.ModeSegmented.SelectedIndex = 1;
            Assert.Equal(before + 1, rig.Worker.Pending);
            Assert.Equal(2, domain.FixedLanes);
            view.CountStepper.Value = 3;
            Assert.Equal(before + 2, rig.Worker.Pending);
            Assert.Equal(3, domain.FixedLanes);
            view.CountStepper.Value = 4;
            Assert.Equal(before + 3, rig.Worker.Pending);

            LinkElement fluid = rig.Select(rig.FluidLink("water", 1800));
            NodeLink fluidDomain = rig.Domain(fluid);
            view = rig.View;
            view.KindSegmented.SelectedIndex = 1;
            Assert.Equal(TransportKind.Pumped, fluidDomain.Transport);
            Assert.Equal("Pump", view.EntityValueLineText.Text);
            view.ViewModel!.PickPump(view.ViewModel.PumpCells[0]);
            Assert.Null(fluidDomain.Pump);
        }

        [AvaloniaFact]
        public void LinkInspector_OverrideMark() {
            using Rig rig = Rig.Open();
            LinkElement link = rig.Select(rig.Link("iron-plate", "iron-gear-wheel", 3));
            LinkSegmentView view = rig.View;
            NodeLink domain = rig.Domain(link);

            Assert.Equal(0, view.EntityDot.Opacity);
            Assert.True(view.EntityRevert.IsReserved);
            Assert.False(view.EntityRow.IsEmphasized);

            view.ViewModel!.PickBelt(view.ViewModel.BeltCells[1]);
            AnimationClock.Settle(250);
            rig.Window.UpdateLayout();

            Assert.Equal(6, view.EntityDot.Bounds.Width);
            Assert.Equal(6, view.EntityDot.Bounds.Height);
            Assert.Equal(108 + 6, Avalonia.VisualExtensions.TranslatePoint(view.EntityDot, new Avalonia.Point(3, 3), view.EntityRow)!.Value.X, 0.5);
            Assert.Equal(6, view.EntityDot.Width);
            Assert.Equal(6, view.EntityDot.Height);
            Assert.Equal(-9, view.EntityDot.Margin.Left);
            Assert.Equal(1, view.EntityDot.Opacity);
            Assert.True(Avalonia.Application.Current!.TryGetResource("Foreman.Color.Accent", Avalonia.Application.Current.ActualThemeVariant, out object? accent));
            Assert.Equal((Avalonia.Media.Color)accent!, Assert.IsAssignableFrom<ISolidColorBrush>(view.EntityDot.Fill).Color);
            Assert.True(view.EntityRow.IsEmphasized);
            Assert.False(view.EntityRevert.IsReserved);
            Assert.Equal(20, view.EntityRevert.Width);
            Assert.Equal(20, view.EntityRevert.Height);
            Assert.Equal(FontWeight.SemiBold, view.EntityRow.GetVisualDescendants().OfType<TextBlock>().First(t => t.Name == "PART_Label").FontWeight);
            string[] lines = view.EntityRow.Note!.Split('\n');
            Assert.Equal("Fast transport belt · 30/s", lines[0]);
            Assert.Equal("Graph default: Transport belt", lines[1]);
            Assert.Equal("Use graph default belt", AutomationProperties.GetName(view.EntityRevert));
            Assert.Equal("Sets it back to Transport belt.", AutomationProperties.GetHelpText(view.EntityRevert));

            Click(view.EntityRevert);
            AnimationClock.Settle(250);
            Assert.Null(domain.Belt);
            Assert.Equal(0, view.EntityDot.Opacity);

            view.KindSegmented.SelectedIndex = 1;
            AnimationClock.Settle(250);
            Assert.Equal("Graph default: Belt", view.KindRow.Note);
            Assert.Equal(1, view.KindDot.Opacity);
            Assert.False(view.KindRevert.IsReserved);
            Click(view.KindRevert);
            Assert.Null(domain.Transport);
            Assert.Null(view.KindRow.Note);
        }

        [AvaloniaFact]
        public void LinkInspector_Needs() {
            using Rig rig = Rig.Open();
            LinkElement plate = rig.Link("iron-plate", "inserter", 3);
            NodeId consumer = plate.ViewModel.ConsumerId;
            NodeId gearSupplier = rig.Viewer.Session.Editor.CreateSupplierNode(rig.Pair("iron-gear-wheel"), new Point(200, 300));
            LinkElement gear = rig.LinkBetween(gearSupplier, consumer, rig.Pair("iron-gear-wheel"), 3);
            rig.Select(plate);
            LinkSegmentView view = rig.View;

            Assert.Equal("½ belt, shared with Iron gear wheel", view.NeedsValue.Text);
            Assert.Equal("3/s needed. Each Transport belt carries 15/s.", view.NeedsRow.Note);
            Assert.True(view.ShowLinkButton.IsVisible);
            Click(view.ShowLinkButton);
            Assert.Same(gear, Assert.Single(rig.Viewer.SelectedLinks));
            Assert.Equal("Iron gear wheel", rig.Window.Inspector.FindControl<TextBlock>("IdentityName")!.Text);

            rig.Select(plate);
            rig.Viewer.Session.Editor.SetLinkOwnBelt(plate.ViewModel.Id, true);
            rig.Recompute();
            Assert.Equal("½ belt, own belt", view.NeedsValue.Text);
            Assert.False(view.ShowLinkButton.IsVisible);

            rig.Viewer.Session.Editor.SetLinkStacked(plate.ViewModel.Id, true);
            rig.Graph.Research = rig.Graph.Research.WithValue(ResearchField.BeltStackBonus, 3);
            rig.Recompute();
            Assert.Equal("3/s needed. Each stacked Transport belt carries 60/s.", view.NeedsRow.Note);

            LinkElement threeLanes = rig.Select(rig.Link("copper-plate", "copper-cable", 22.5, new Point(-500, 0)));
            Assert.Equal("1½ belts", rig.View.NeedsValue.Text);

            LinkElement pumped = rig.Select(rig.FluidLink("water", 1800));
            rig.Viewer.Session.Editor.SetLinkTransport(pumped.ViewModel.Id, TransportKind.Pumped);
            rig.Recompute();
            Assert.Equal("2 pumps", rig.View.NeedsValue.Text);
            Assert.Equal("1800/s needed. Each Pump moves 1200/s.", rig.View.NeedsRow.Note);
            Assert.Equal("Pumps", (string)rig.View.CountGroup.Header!);

            rig.Viewer.Session.Editor.SetLinkTransport(pumped.ViewModel.Id, TransportKind.Pipeline);
            rig.Rate(pumped, 1200);
            Assert.Equal("1 pipeline", rig.View.NeedsValue.Text);
            Assert.Equal("1200/s needed. A pipeline moves up to 6000/s.", rig.View.NeedsRow.Note);
            Assert.False(rig.View.ModeRow.IsVisible);
        }

        [AvaloniaFact]
        public void LinkInspector_FixedNote() {
            using Rig rig = Rig.Open();
            LinkElement link = rig.Select(rig.Link("iron-plate", "iron-gear-wheel", 3));
            rig.Viewer.Session.Editor.SetLinkFixedCount(link.ViewModel.Id, 1);
            rig.Recompute();
            Assert.Equal("1 lane makes ½ belt.", rig.View.CountRow.Note);

            LinkElement pumped = rig.Select(rig.FluidLink("water", 600));
            rig.Viewer.Session.Editor.SetLinkTransport(pumped.ViewModel.Id, TransportKind.Pumped);
            rig.Viewer.Session.Editor.SetLinkFixedCount(pumped.ViewModel.Id, 1);
            rig.Recompute();
            Assert.Equal("Pumps", rig.View.CountRow.Label);
            Assert.Equal("1 pump moves 1200/s.", rig.View.CountRow.Note);
            Assert.Equal(99, rig.View.CountStepper.Maximum);
        }

        [AvaloniaFact]
        public void LinkInspector_Stacked() {
            using Rig rig = Rig.Open();
            LinkElement link = rig.Select(rig.Link("iron-plate", "iron-gear-wheel", 3));
            LinkSegmentView view = rig.View;

            Assert.Equal("Belt stacking isn’t researched in this graph, so counts treat this belt as unstacked.", view.OptionsRow.Note);
            Assert.True(view.OptionsRow.NoteIsWarning);

            rig.Graph.Research = rig.Graph.Research.WithValue(ResearchField.BeltStackBonus, 3);
            rig.Recompute();
            Assert.Equal("Belt stack size is +3, so each belt carries 60/s.", view.OptionsRow.Note);
            Assert.False(view.OptionsRow.NoteIsWarning);
            Assert.NotNull(link);
        }

        [AvaloniaFact]
        public void LinkInspector_OverConstrained() {
            using Rig rig = Rig.Open();
            LinkElement link = rig.Link("iron-plate", "iron-gear-wheel", 60);
            NodeLink domain = rig.Domain(link);
            domain.Belt = rig.Cache.Belts["fast-transport-belt"];
            domain.FixedLanes = 2;
            domain.OverrunPerSec = 30;
            rig.Select(link);
            rig.Recompute();
            LinkSegmentView view = rig.View;

            Assert.True(view.ErrorBlock.IsVisible);
            Assert.Equal(NoticeTone.Error, view.ErrorBlock.Tone);
            Assert.Equal("Two lanes carry 30/s, but this link needs 60/s. Raise the lanes or set them to Auto.", view.ErrorBlock.Text);
            Assert.Same(view.ErrorBlock, ((Panel)view.CountGroup.Content!).Children[0]);
            Assert.Contains("error", view.NeedsValue.Classes);
            Assert.Equal("Over by 1 belt.", view.NeedsRow.Note);
            Assert.Null(rig.Window.TitleBarSolveStatus.ErrorContent);
            Assert.NotEqual(SolveStatusState.Failed, rig.Window.TitleBarSolveStatus.State);

            LinkElement pumped = rig.FluidLink("water", 1800);
            NodeLink pumpedDomain = rig.Domain(pumped);
            pumpedDomain.Transport = TransportKind.Pumped;
            pumpedDomain.FixedPumps = 1;
            pumpedDomain.OverrunPerSec = 600;
            rig.Select(pumped);
            rig.Recompute();
            Assert.Equal("One pump moves 1200/s, but this link needs 1800/s. Raise the pumps or set them to Auto.", rig.View.ErrorBlock.Text);
            Assert.Equal("Over by 1 pump.", rig.View.NeedsRow.Note);

            LinkElement pipe = rig.FluidLink("crude-oil", 6200);
            rig.Select(pipe);
            rig.Recompute();
            Assert.False(rig.View.ErrorBlock.IsVisible);
            Assert.True(rig.View.WarningBlock.IsVisible);
            Assert.Equal(NoticeTone.Warning, rig.View.WarningBlock.Tone);
            Assert.Equal("This link carries 6200/s. A pipeline moves up to 6000/s, so use pumps or split the line.", rig.View.WarningBlock.Text);
        }

        [AvaloniaFact]
        public void LinkInspector_TrainBots_NoData() {
            using Rig rig = Rig.Open();
            LinkElement link = rig.Select(rig.Link("iron-plate", "iron-gear-wheel", 3));
            LinkSegmentView view = rig.View;

            view.KindSegmented.SelectedIndex = 1;
            Assert.True(view.NoCountRow.IsVisible);
            Assert.Equal("Trains are counted on a train network. Route this item through a train node to count them.", view.NoCountRow.Note);
            Assert.False(view.EntityRow.IsVisible);
            Assert.False(view.OptionsRow.IsVisible);
            Assert.False(view.CountGroup.IsVisible);
            view.KindSegmented.SelectedIndex = 2;
            Assert.Equal("Robots are counted on a bot network. Route this item through a bot node to count them.", view.NoCountRow.Note);
            view.KindSegmented.SelectedIndex = 0;
            Assert.False(view.NoCountRow.IsVisible);

            NodeLink domain = rig.Domain(link);
            domain.SupplierNode.SolveState = NodeSolveState.Stale;
            rig.Recompute();
            Assert.Contains("stale", view.NeedsValue.Classes);
            Assert.Equal(FontStyle.Italic, view.NeedsValue.FontStyle);
            Assert.Equal("These counts are from the last solve that worked.", view.NeedsRow.Note);

            domain.SupplierNode.SolveState = NodeSolveState.NeverSolved;
            rig.Recompute();
            Assert.Equal("—", view.NeedsValue.Text);
            Assert.Equal("Counts show once a solve works.", view.NeedsRow.Note);
            domain.SupplierNode.SolveState = NodeSolveState.Current;
            rig.Recompute();

            DataCache cache = rig.Cache;
            PropertyInfo version = typeof(DataCache).GetProperty(nameof(DataCache.Version))!;
            PropertyInfo name = typeof(DataCache).GetProperty(nameof(DataCache.PresetName))!;
            object? oldVersion = version.GetValue(cache), oldName = name.GetValue(cache);
            try {
                version.SetValue(cache, 1);
                name.SetValue(cache, "Vanilla Old");
                rig.Recompute();
                Assert.True(view.NoDataPanel.IsVisible);
                Assert.Equal("No belt data in this preset|“Vanilla Old” was made by an older version of Foreman. Update it from Factorio in Settings > Presets to count belts.", Text(view.NoDataPanel));
                Assert.Equal("Open Presets…", Assert.IsType<Button>(Assert.Single(view.NoDataPanel.Buttons!.Items)).Content);
                Assert.False(view.EntityRow.IsVisible);
                Assert.False(view.OptionsRow.IsVisible);
                Assert.False(view.CountGroup.IsVisible);
            } finally {
                version.SetValue(cache, oldVersion);
                name.SetValue(cache, oldName);
            }

            Dictionary<string, IBelt> store = InspectorTestSupport.Store(cache).Belts;
            KeyValuePair<string, IBelt>[] saved = [.. store];
            try {
                store.Clear();
                rig.Recompute();
                Assert.False(view.NoDataPanel.IsVisible);
                Assert.True(view.EntityRow.IsVisible);
                Assert.Equal("No belt in this preset.", view.EntityRow.Error);
                Assert.Equal("None", view.EntityValueLineText.Text);
            } finally {
                foreach ((string key, IBelt belt) in saved)
                    store[key] = belt;
            }
        }

        [AvaloniaFact]
        public void LinkInspector_SeveralLinks() {
            using Rig rig = Rig.Open();
            LinkElement first = rig.Link("iron-plate", "iron-gear-wheel", 3, new Point(-400, 0));
            LinkElement second = rig.Link("copper-plate", "copper-cable", 3, new Point(400, 0));
            rig.Viewer.SelectLink(first, additive: false);
            rig.Viewer.SelectLink(second, additive: true);
            Dispatcher.UIThread.RunJobs();
            rig.Window.UpdateLayout();

            InspectorViewModel inspector = rig.Window.ViewModel.Inspector;
            Assert.Null(inspector.Link);
            Assert.True(inspector.ShowsSeveralLinks);
            Assert.True(inspector.IsVisible);
            Assert.Equal("2 links selected", inspector.SeveralLinksText);
            TextBlock state = rig.Window.Inspector.FindControl<TextBlock>("SeveralLinksState")!;
            Assert.True(state.IsEffectivelyVisible);
            Assert.Equal("2 links selected", state.Text);
            Assert.False(rig.Window.Inspector.FindControl<Foreman.Mac.Views.Networks.NetworksListView>("NetworksList")!.IsEffectivelyVisible);
        }

        [AvaloniaFact]
        public void LinkInspector_Keyboard() {
            using Rig rig = Rig.Open();
            LinkElement link = rig.Link("iron-plate", "iron-gear-wheel", 3);
            GraphCanvasControl canvas = rig.Window.GraphCanvas;
            BaseNodeElement owner = link.SupplierElement!;
            rig.Window.Activate();
            canvas.Focus(NavigationMethod.Tab);
            canvas.FocusNode(owner);
            CanvasKeys.KeyDownOnCanvas(canvas, Key.Tab, KeyModifiers.Alt);
            Assert.Same(link, canvas.FocusedLink);

            CanvasKeys.KeyDownOnCanvas(canvas, Key.Return);
            Dispatcher.UIThread.RunJobs();
            LinkSegmentView view = rig.View;
            Assert.True(rig.Window.Inspector.IsVisible);
            Assert.True(rig.Window.Inspector.IsKeyboardFocusWithin);
            Assert.True(view.KindSegmented.IsKeyboardFocusWithin);

            CanvasKeys.KeyDownOn(view.KindSegmented, Key.Escape);
            Assert.True(canvas.IsFocused);
            Assert.Same(link, canvas.FocusedLink);

            CanvasKeys.KeyDownOnCanvas(canvas, Key.Return);
            Assert.True(view.KindSegmented.IsKeyboardFocusWithin);
            CanvasKeys.KeyDownOn(view.KindSegmented, Key.Tab, KeyModifiers.Control | KeyModifiers.Shift);
            Assert.True(canvas.IsFocused);
            Assert.Same(link, canvas.FocusedLink);

            rig.Viewer.Session.Editor.SetLinkBelt(link.ViewModel.Id, "fast-transport-belt");
            rig.Recompute();
            Assert.False(view.EntityRevert.IsReserved);
            CanvasKeys.KeyDownOn(view.EntityGrid, Key.Back, KeyModifiers.Meta);
            Assert.Null(rig.Domain(link).Belt);
            Assert.True(view.EntityRevert.IsReserved);
        }

        [AvaloniaFact]
        public void LinkInspector_TabOrder() {
            using Rig rig = Rig.Open();
            LinkElement plate = rig.Link("iron-plate", "inserter", 3);
            NodeId gearSupplier = rig.Viewer.Session.Editor.CreateSupplierNode(rig.Pair("iron-gear-wheel"), new Point(200, 300));
            rig.LinkBetween(gearSupplier, plate.ViewModel.ConsumerId, rig.Pair("iron-gear-wheel"), 3);
            rig.Select(plate);
            LinkSegmentView view = rig.View;

            Assert.Equal(["Kind", "Belt", "Stacked", "Own belt", "Mode", "Show Link"], TabStops(view));

            view.ModeSegmented.SelectedIndex = 1;
            rig.Recompute();
            Assert.Equal(["Kind", "Belt", "Stacked", "Own belt", "Mode", "Lanes"], TabStops(view));
        }

        private static string[] TabStops(LinkSegmentView view) {
            (string Name, Control Landmark)[] landmarks = [
                ("Kind", view.KindSegmented), ("Belt", view.EntityGrid), ("Stacked", view.StackedBox), ("Own belt", view.OwnBeltBox),
                ("Mode", view.ModeSegmented), ("Lanes", view.CountStepper), ("Show Link", view.ShowLinkButton)];
            var order = new List<string>();
            foreach (InputElement stop in view.GetVisualDescendants().OfType<InputElement>().Where(c => c.Focusable && KeyboardNavigation.GetIsTabStop(c) && c.IsEffectivelyEnabled && c.IsEffectivelyVisible)) {
                string? name = landmarks.FirstOrDefault(l => ReferenceEquals(l.Landmark, stop) || l.Landmark.IsVisualAncestorOf(stop)).Name;
                if (name is not null && !order.Contains(name))
                    order.Add(name);
            }
            return [.. order];
        }

        [AvaloniaFact]
        public void VoiceOver_LinkInspector() {
            using Rig rig = Rig.Open();
            LinkElement plate = rig.Link("iron-plate", "inserter", 3);
            NodeId gearSupplier = rig.Viewer.Session.Editor.CreateSupplierNode(rig.Pair("iron-gear-wheel"), new Point(200, 300));
            LinkElement gear = rig.LinkBetween(gearSupplier, plate.ViewModel.ConsumerId, rig.Pair("iron-gear-wheel"), 3);
            rig.Viewer.Session.Editor.SetLinkBelt(plate.ViewModel.Id, "fast-transport-belt");
            rig.Viewer.Session.Editor.SetLinkBelt(gear.ViewModel.Id, "fast-transport-belt");
            rig.Recompute();
            rig.Select(plate);
            LinkSegmentView view = rig.View;

            Assert.Equal("Link inspector", AutomationProperties.GetName(view.FindControl<StackPanel>("Root")!));
            Assert.Equal("Iron plate, link from Iron plate to Inserter", AutomationProperties.GetName(rig.Window.Inspector.FindControl<Border>("IdentityRow")!));
            Assert.Equal("Transport", AutomationProperties.GetName(view.KindSegmented));
            Assert.Equal("Graph default: Belt.", AutomationProperties.GetHelpText(view.KindSegmented));
            Assert.Equal("Belt", AutomationProperties.GetName(view.EntityGrid));
            PickCell cell = view.EntityGrid.GetVisualDescendants().OfType<PickCell>().ElementAt(1);
            Assert.Equal("Fast transport belt, 30 items per second", AutomationProperties.GetName(cell));
            Assert.NotNull(view.ViewModel!.PartnerLinkId);
            Assert.Equal("Use graph default belt", AutomationProperties.GetName(view.EntityRevert));
            Assert.Equal("Sets it back to Transport belt.", AutomationProperties.GetHelpText(view.EntityRevert));
            Assert.Equal("Belt count", AutomationProperties.GetName((Control)view.ModeRow.Content!));
            Assert.Equal("Needs, ½ belt, shared with Iron gear wheel. 3 per second needed.", AutomationProperties.GetName((Control)view.NeedsRow.Content!));
            Assert.Equal("Selects the link that shares this belt.", AutomationProperties.GetHelpText(view.ShowLinkButton));

            view.ModeSegmented.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Lanes", AutomationProperties.GetName(view.CountStepper));
            Assert.Equal("1 lane", ControlAutomationPeer.CreatePeerForElement(view.CountStepper).GetProvider<IValueProvider>()!.Value);
            view.CountStepper.Value = 2;
            Assert.Equal("2 lanes", ControlAutomationPeer.CreatePeerForElement(view.CountStepper).GetProvider<IValueProvider>()!.Value);
            Assert.Equal("2 lanes make 1 belt.", AutomationProperties.GetHelpText(view.CountStepper));

            LinkElement pumped = rig.Select(rig.FluidLink("water", 1800));
            rig.Viewer.Session.Editor.SetLinkTransport(pumped.ViewModel.Id, TransportKind.Pumped);
            rig.Recompute();
            Assert.Equal("Pump count", AutomationProperties.GetName((Control)rig.View.ModeRow.Content!));
            Assert.Equal("Pump", AutomationProperties.GetName(rig.View.EntityGrid));
        }

        [AvaloniaFact]
        public void LinkInspector_Network_KindIsReadOnlyAndTheTrainGroupShowsLoadsAndTheNetwork() {
            using Rig rig = Rig.Open();
            Network network = rig.Network(NetworkKind.Train);
            NodeId node = rig.NetworkNode(network, 0);
            LinkElement link = rig.Select(rig.Load(node, "iron-plate", 10, 1));
            LinkSegmentView view = rig.View;

            Assert.True(view.KindReadOnly.IsEffectivelyVisible);
            Assert.False(view.KindSegmented.IsVisible);
            Assert.Equal("Train", view.KindReadOnlyText.Text);
            Assert.Equal("Kit.Glyph.Train.14", view.KindGlyphKey);
            Assert.Equal("Set by the network node. Links into and out of a network node use its kind.", view.KindRow.Note);
            Assert.True(view.KindRevert.IsReserved);
            Assert.False(view.EntityRow.IsVisible);
            Assert.False(view.OptionsRow.IsVisible);
            Assert.False(view.CountGroup.IsVisible);
            Assert.False(view.NoCountRow.IsVisible);

            Assert.True(view.NetworkGroup.IsEffectivelyVisible);
            Assert.Equal("Train", view.NetworkGroup.Header);
            Assert.False(view.ShortBlock.IsVisible);
            Assert.Equal(network.Name, view.NetworkValue.Text);
            Assert.Equal("Show Network", view.ShowNetworkButton.Content);
            Assert.Equal("Loads", view.FigureRow.Label);
            Assert.Equal("0.15/min", view.FigureValue.Text);
            Assert.Equal("Wagon loads of Iron plate on this link.", view.FigureRow.Note);
            Assert.Equal("Loads, 0.15 per minute", AutomationProperties.GetName((Control)view.FigureRow.Content!));
            Assert.Equal("10/s", view.RateValue.Text);
            Assert.DoesNotContain("error", view.RateValue.Classes);
            Assert.Same(link, rig.Viewer.SelectedLinks.Single());
        }

        [AvaloniaFact]
        public void LinkInspector_Network_ShortLinkReadsGotOfWantedInErrorWithTheShortBlock() {
            using Rig rig = Rig.Open();
            Network network = rig.Network(NetworkKind.Train);
            NodeId supplierNode = rig.NetworkNode(network, 0);
            rig.Load(supplierNode, "iron-plate", 6, 1);
            LinkElement pull = rig.Unload(supplierNode, "iron-plate", 6, 10, 2);
            rig.Select(pull);
            LinkSegmentView view = rig.View;

            Assert.Equal("6 of 10/s", view.RateValue.Text);
            Assert.Contains("error", view.RateValue.Classes);
            Assert.True(view.ShortBlock.IsEffectivelyVisible);
            Assert.Equal(NoticeTone.Error, view.ShortBlock.Tone);
            Assert.Equal($"{network.Name} takes in 6/s of Iron plate, but its nodes pull 10/s. Feed more Iron plate into the network, or pull less.", view.ShortBlock.Text);
        }

        [AvaloniaFact]
        public void LinkInspector_Network_BotLinksShowTheRobotShareAndShowNetworkOpensTheBody() {
            using Rig rig = Rig.Open();
            Network network = rig.Network(NetworkKind.Bots);
            rig.Viewer.Session.Editor.SetNetworkFigure(network.Id, 100);
            NodeId node = rig.NetworkNode(network, 0);
            LinkElement link = rig.Select(rig.Load(node, "iron-plate", 10, 1));
            rig.Recompute();
            LinkSegmentView view = rig.View;

            Assert.Equal("Bots", view.KindReadOnlyText.Text);
            Assert.Equal("Bots", view.NetworkGroup.Header);
            Assert.Equal("Robots", view.FigureRow.Label);
            Assert.Matches(@"^about \d+ of \d+$", view.FigureValue.Text);
            Assert.Equal($"This link’s share of {network.Name}.", view.FigureRow.Note);

            Click(view.ShowNetworkButton);
            Assert.Same(network, rig.Window.ViewModel.Inspector.OpenedNetwork);
            Assert.False(rig.Window.ViewModel.Inspector.OpenedFromList);
            Assert.Same(link, rig.Viewer.SelectedLinks.Single());
        }

        [AvaloniaFact]
        public void LinkInspector_OrdinaryTrainLink_KeepsTheSegmentedKindAndTheNoteWithoutANetworkGroup() {
            using Rig rig = Rig.Open();
            rig.Select(rig.Link("iron-plate", "iron-gear-wheel", 3));
            LinkSegmentView view = rig.View;

            view.KindSegmented.SelectedIndex = 1;
            Assert.True(view.KindSegmented.IsVisible);
            Assert.False(view.KindReadOnly.IsVisible);
            Assert.False(view.NetworkGroup.IsVisible);
            Assert.Equal("Trains are counted on a train network. Route this item through a train node to count them.", view.NoCountRow.Note);
            Assert.Equal("3/s", view.RateValue.Text);
        }
    }
}
