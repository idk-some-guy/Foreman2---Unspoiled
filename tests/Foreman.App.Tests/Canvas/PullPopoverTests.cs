using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.DataCaching.DataTypes;
using Foreman.App.Canvas;
using Foreman.App.Canvas.Automation;
using Foreman.App.Canvas.Elements;
using Foreman.App.Tests.support;
using Foreman.App.Views.Networks;
using Foreman.Kit.Platform;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using System.Linq;
using Xunit;
using DrawingPoint = System.Drawing.Point;

namespace Foreman.App.Tests.Canvas {
    public sealed class PullPopoverTests {
        private static (NetworkRig Rig, NetworkNodeElement Loader, NetworkNodeElement Puller) PullRig(params string[] pulled) {
            NetworkRig rig = NetworkRig.CreateWithTrainData();
            Network network = rig.Train("Main");
            NetworkNodeElement loader = rig.Node(network, new DrawingPoint(-300, 0));
            NetworkNodeElement puller = rig.Node(network, new DrawingPoint(300, 0));
            rig.Supply(loader, "iron-plate", new DrawingPoint(-300, 300), 30);
            rig.Supply(loader, "copper-plate", new DrawingPoint(-100, 300), 10);
            rig.Supply(loader, "water", new DrawingPoint(100, 300), 5);
            foreach (string item in pulled)
                rig.Pull(puller, item, new DrawingPoint(300, -300), 3);
            rig.Layout();
            return (rig, loader, puller);
        }

        private static PullPopover Open(NetworkRig rig, NetworkNodeElement node) {
            rig.Viewer.Context.PullItemRequested!(rig.Domain(node));
            Dispatcher.UIThread.RunJobs();
            return rig.Control.OpenPullPopover!;
        }

        [AvaloniaFact]
        public void PullPopover_Content() {
            (NetworkRig rig, _, NetworkNodeElement puller) = PullRig("iron-plate");
            using (rig) {
                PullPopover popover = Open(rig, puller);

                Assert.Equal("Pull from Main", popover.Title.Text);
                Assert.Equal(236, popover.Frame.PanelWidth);
                Assert.Equal(6, popover.Grid.Columns);
                Assert.Equal(["Copper plate", "Water"], popover.Grid.Slots.Select(s => s.Name));
                Assert.Equal(0, popover.Grid.FocusedIndex);
                Assert.Equal("Copper plate · 10/s on the network", popover.Caption.Text);
                Assert.True(popover.Scroll.MaxHeight > 0 && double.IsFinite(popover.Scroll.MaxHeight));
            }
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Mac, true)]
        [InlineData(UiChrome.Kde, false)]
        [InlineData(UiChrome.Gnome, false)]
        public void PullPopover_IsTheSameWidthWithItsPickGridUnderEveryChrome(UiChrome chrome, bool hostIsMac) {
            using var scope = ChromeScope.Open(chrome, hostIsMac);
            (NetworkRig rig, _, NetworkNodeElement puller) = PullRig("iron-plate");
            using (rig) {
                PullPopover popover = Open(rig, puller);

                Assert.Equal(236, popover.Frame.PanelWidth);
                Assert.Equal(236, popover.Frame.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Panel").Bounds.Width);
                Assert.Equal(6, popover.Grid.Columns);
                Assert.Equal(["Copper plate", "Water"], popover.Grid.Slots.Select(s => s.Name));
            }
        }

        [AvaloniaFact]
        public void PullPopover_ABotNetworkOffersNoFluids() {
            using NetworkRig rig = NetworkRig.Create();
            Network bots = rig.Bots("Air");
            NetworkNodeElement loader = rig.Node(bots, new DrawingPoint(-300, 0));
            NetworkNodeElement fresh = rig.Node(bots, new DrawingPoint(300, 0));
            rig.Supply(loader, "iron-plate", new DrawingPoint(-300, 300), 2);
            rig.Layout();

            PullPopover popover = Open(rig, fresh);

            Assert.Equal(["Iron plate"], popover.Grid.Slots.Select(s => s.Name));
        }

        [AvaloniaFact]
        public void PullPopover_TrainNodeListsEveryUnpulledItemMostCarriedFirst() {
            (NetworkRig rig, _, _) = PullRig();
            using (rig) {
                NetworkNodeElement fresh = rig.Node(rig.Graph.Networks.Single(), new DrawingPoint(0, 600));
                rig.Layout();
                PullPopover popover = Open(rig, fresh);
                Assert.Equal(["Iron plate", "Copper plate", "Water"], popover.Grid.Slots.Select(s => s.Name));
                Assert.Equal("Iron plate · 30/s on the network", popover.Caption.Text);
            }
        }

        [AvaloniaFact]
        public void PullPopover_EmptyCaptionIsVerbatim() {
            using NetworkRig rig = NetworkRig.Create();
            Network network = rig.Train("Quiet");
            NetworkNodeElement node = rig.Node(network, new DrawingPoint(0, 0));
            rig.Layout();

            PullPopover popover = Open(rig, node);

            Assert.Equal("Nothing on Quiet yet. Link an item into one of its nodes first.", popover.Caption.Text);
            Assert.Empty(popover.Grid.Slots);
        }

        [AvaloniaFact]
        public void PullPopover_Keys() {
            (NetworkRig rig, _, NetworkNodeElement puller) = PullRig("iron-plate");
            using (rig) {
                ItemQualityPair copper = rig.Pair("copper-plate");
                PullPopover popover = Open(rig, puller);
                popover.Grid.Focus();
                Dispatcher.UIThread.RunJobs();

                CanvasKeys.KeyDownOn(popover.Grid, Key.Right);
                Assert.Equal(1, popover.Grid.FocusedIndex);
                Assert.Equal("Water · 5/s on the network", popover.Caption.Text);
                CanvasKeys.KeyDownOn(popover.Grid, Key.Left);
                Assert.Equal(0, popover.Grid.FocusedIndex);

                ItemQualityPair? chosen = null;
                popover.ItemChosen += (_, item) => chosen = item;
                CanvasKeys.KeyDownOn(popover.Grid, Key.Return);

                Assert.Equal(copper, chosen);
                Assert.Null(rig.Control.OpenPullPopover);
                Assert.NotNull(rig.Control.OpenRadial);
                Assert.Equal(rig.Control.LastNewNodeLinkDragRequest!.Value.Item, copper);
                Assert.Same(puller, rig.Control.LastNewNodeLinkDragRequest!.Value.OriginElement);
                Assert.Equal(NewNodeType.Consumer, rig.Control.LastNewNodeLinkDragRequest!.Value.NodeType);
            }
        }

        [AvaloniaFact]
        public void PullPopover_ChoosingOpensTheRadialOnThePullTab_AndNoLinkMeansNoTab() {
            (NetworkRig rig, _, NetworkNodeElement puller) = PullRig("iron-plate");
            using (rig) {
                rig.Viewer.Context.HoveredNode = puller;
                rig.Layout();
                ItemTabElement pull = puller.PullTab!;
                NetworkNode domain = rig.Domain(puller);
                ItemQualityPair copper = rig.Pair("copper-plate");
                PullPopover popover = Open(rig, puller);
                popover.Grid.Focus();
                CanvasKeys.KeyDownOn(popover.Grid, Key.Return);

                Point tab = rig.Control.Viewport.GraphToScreen(pull.LocalToGraph(new DrawingPoint(0, 0)));
                Assert.True(((Vector)(rig.Control.OpenRadial!.Ring.Bounds.Center - tab)).Length < 2);
                Assert.DoesNotContain(copper, domain.Outputs);

                CanvasKeys.KeyDownOn(rig.Control.OpenRadial!.Ring, Key.Escape);
                Assert.Null(rig.Control.OpenRadial);
                Assert.DoesNotContain(copper, domain.Outputs);
                Assert.DoesNotContain(puller.OutputTabs, t => t.Item == copper);

                popover = Open(rig, puller);
                popover.Grid.Focus();
                CanvasKeys.KeyDownOn(popover.Grid, Key.Return);
                CanvasKeys.KeyDownOn(rig.Control.OpenRadial!.Ring, Key.A);
                rig.Control.OpenRadialFallback!.Items.Single(r => r.Text == "Output").Activate!();
                rig.Layout();

                Assert.Contains(copper, domain.Outputs);
                Assert.Contains(puller.OutputTabs, t => t.Item == copper);
            }
        }

        [AvaloniaFact]
        public void PullPopover_EscapeClosesAndReturnsFocusToTheCanvas() {
            (NetworkRig rig, _, NetworkNodeElement puller) = PullRig("iron-plate");
            using (rig) {
                PullPopover popover = Open(rig, puller);
                popover.Grid.Focus();

                CanvasKeys.KeyDownOn(popover.Grid, Key.Escape);

                Assert.Null(rig.Control.OpenPullPopover);
                Assert.True(rig.Control.IsFocused);
            }
        }

        [AvaloniaFact]
        public void PullTab_ClickAndInvokeOpenThePopover() {
            (NetworkRig rig, _, NetworkNodeElement puller) = PullRig("iron-plate");
            using (rig) {
                rig.Viewer.Context.HoveredNode = puller;
                rig.Layout();
                ItemTabElement pull = puller.PullTab!;

                AutomationPeer node = ControlAutomationPeer.CreatePeerForElement(rig.Control).GetChildren().Single(p => p is NodeAutomationPeer n && n.Node == puller);
                AutomationPeer tab = node.GetChildren().Single(c => c.GetAutomationId()!.EndsWith("-pull", System.StringComparison.Ordinal));
                Assert.Equal("Pull an item from Main", tab.GetName());
                tab.GetProvider<IInvokeProvider>()!.Invoke();
                Dispatcher.UIThread.RunJobs();
                Assert.NotNull(rig.Control.OpenPullPopover);

                rig.Control.ClosePanels();
                Assert.Null(rig.Control.OpenPullPopover);
                rig.Viewer.Context.HoveredNode = puller;
                rig.Layout();
                pull = puller.PullTab!;
                puller.MouseUpLeft(pull.LocalToGraph(new DrawingPoint(0, 0)));
                Dispatcher.UIThread.RunJobs();
                Assert.NotNull(rig.Control.OpenPullPopover);
            }
        }

        [AvaloniaFact]
        public void VoiceOver_QuickAddAndPopover_PopoverNames() {
            (NetworkRig rig, _, NetworkNodeElement puller) = PullRig("iron-plate");
            using (rig) {
                PullPopover popover = Open(rig, puller);

                Assert.Equal("Pull from Main", AutomationProperties.GetName(popover.Frame));
                Assert.Equal("Pull from Main", popover.Grid.GroupLabel);
                Assert.Equal("Copper plate, 10 per second on the network", popover.Grid.Slots[0].SpokenName);
            }
        }
    }
}
