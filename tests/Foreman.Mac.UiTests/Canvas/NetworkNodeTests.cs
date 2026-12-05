using Avalonia.Headless.XUnit;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Mac.Canvas.Elements;
using Foreman.Mac.Canvas.KitSkia;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.Views.Networks;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.Mac.Canvas;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Xunit;

namespace Foreman.Mac.UiTests.Canvas {
    public class NetworkNodeTests {
        private static string Detail(NetworkNodeElement element) => element.DetailText;

        [AvaloniaTheory]
        [InlineData(NetworkKind.Train, "Kit.Glyph.Train")]
        [InlineData(NetworkKind.Bots, "Kit.Glyph.Bots")]
        public void Anatomy_StripTitleBoxGlyphAndHeight(NetworkKind kind, string glyph) {
            using NetworkRig rig = NetworkRig.Create();
            Network network = kind == NetworkKind.Train ? rig.Train("Main line") : rig.Bots("Main line");
            NetworkNodeElement node = rig.Node(network, new Point(0, 0));
            rig.Layout();
            CanvasTokens tokens = TokenBridge.Current;

            Assert.Equal(tokens.NodeNetwork, node.TypeStripColor);
            Assert.Equal("Main line", node.NodeName);
            Assert.Equal(96, node.Height);
            Assert.True(node.Width >= 144);
            SKRect box = node.TitleIconRect();
            Assert.Equal(26f, box.Width);
            Assert.Equal(26f, box.Height);
            Assert.Equal(glyph, node.TitleGlyphKey);
            SKRect mark = node.TitleGlyphRect();
            Assert.Equal(16f, mark.Width);
            Assert.Equal(box.MidX, mark.MidX, 0.5);
            Assert.Equal(box.MidY, mark.MidY, 0.5);

            using SKSurface surface = rig.Paint();
            PixelColors.AssertClose(tokens.NodeNetwork, rig.Pixel(surface, node.TypeStripRect().MidX, node.TypeStripRect().MidY));
            PixelColors.AssertClose(tokens.WellBackground, rig.Pixel(surface, box.Left + 3, box.MidY));
        }

        [AvaloniaFact]
        public void DetailText_ReadsEveryDesignerState() {
            using NetworkRig rig = NetworkRig.CreateWithTrainData();
            NetworkNodeElement empty = rig.Node(rig.Train(), new Point(-600, 0));
            rig.Layout();
            Assert.Equal("No items yet", Detail(empty));
            Assert.Equal(TokenBridge.Current.TextTertiary, empty.Texts.Single(t => t.Role == NodeTextRole.Detail).Color);

            NetworkNodeElement loader = rig.Node(rig.Train("Main"), new Point(0, 0));
            LinkElement supply = rig.Supply(loader, "iron-plate", new Point(0, 300));
            rig.Layout();
            NetworkNode domain = rig.Domain(loader);
            NetworkNodeCount count = rig.Graph.NetworkCounts.For(domain)!;
            Assert.Equal(NetworkText.NodeDetail(domain, count, true, false), Detail(loader));
            Assert.Matches(@"^\d+ stations? ?", Detail(loader));
            Assert.False(loader.IsDetailItalic);
            Assert.Null(loader.DetailTooltip);

            domain.SolveState = NodeSolveState.Stale;
            rig.Layout();
            Assert.True(loader.IsDetailItalic);
            Assert.Equal(TokenBridge.Current.TextSecondary, loader.Texts.First(t => t.Role == NodeTextRole.Detail).Color);

            domain.SolveState = NodeSolveState.NeverSolved;
            rig.Layout();
            Assert.Equal("—", Detail(loader));
            Assert.False(loader.IsDetailItalic);

            NetworkNodeElement bot = rig.Node(rig.Bots(), new Point(600, 0));
            rig.Supply(bot, "iron-plate", new Point(600, 300));
            rig.Domain(bot).SolveState = NodeSolveState.NeverSolved;
            rig.Layout();
            Assert.Equal("—", Detail(bot));
            rig.Settle();
            rig.Layout();
            Assert.Equal("Bot network", Detail(bot));
        }

        [AvaloniaFact]
        public void DetailText_WithoutPresetDataIsItalicAndExplains() {
            using NetworkRig rig = NetworkRig.Create();
            rig.Graph.NetworkFigures = NetworkFigures.None;
            NetworkNodeElement train = rig.Node(rig.Train(), new Point(0, 0));
            NetworkNodeElement bot = rig.Node(rig.Bots(), new Point(400, 0));
            rig.Supply(train, "iron-plate", new Point(0, 300));
            rig.Supply(bot, "iron-plate", new Point(400, 300));
            rig.Layout();

            Assert.Equal("No train data", Detail(train));
            Assert.True(train.IsDetailItalic);
            Assert.Equal(TokenBridge.Current.TextTertiary, train.Texts.Single(t => t.Role == NodeTextRole.Detail).Color);
            string preset = rig.Viewer.Context.DCache?.PresetName ?? "";
            Assert.Equal(NetworkText.NoDataTooltip(preset, NetworkKind.Train), train.DetailTooltip);
            Assert.Equal("No bot data", Detail(bot));
            Assert.Equal(NetworkText.NoDataTooltip(preset, NetworkKind.Bots), bot.DetailTooltip);
        }

        [AvaloniaFact]
        public void DynamicTabs_AppearAndVanishWithLinksInputsBelowOutputsAbove() {
            using NetworkRig rig = NetworkRig.Create();
            NetworkNodeElement node = rig.Node(rig.Train(), new Point(0, 0));
            rig.Layout();
            Assert.Empty(node.InputTabs);
            Assert.Empty(node.OutputTabs);
            int bareWidth = node.Width;

            LinkElement iron = rig.Supply(node, "iron-plate", new Point(-200, 300));
            LinkElement copper = rig.Supply(node, "copper-plate", new Point(200, 300));
            LinkElement pull = rig.Pull(node, "iron-plate", new Point(0, -300));
            rig.Layout();

            Assert.Equal(2, node.InputTabs.Count);
            ItemTabElement output = Assert.Single(node.OutputTabs);
            Assert.All(node.InputTabs, t => Assert.True(t.Location.Y > 0));
            Assert.True(output.Location.Y < 0);
            Assert.Same(output, pull.SupplierTab);
            Assert.Same(node.InputTabs.Single(t => t.Item == iron.Item), iron.ConsumerTab);

            rig.Viewer.Session.Editor.DeleteLink(copper.ViewModel.Id);
            rig.Viewer.Session.Editor.DeleteLink(pull.ViewModel.Id);
            rig.Layout();
            Assert.Single(node.InputTabs);
            Assert.Empty(node.OutputTabs);
            Assert.Equal(bareWidth, node.Width);
        }

        [AvaloniaFact]
        public void DynamicTabs_WidenTheCardToTheTabRun() {
            using NetworkRig rig = NetworkRig.Create();
            NetworkNodeElement node = rig.Node(rig.Train(), new Point(0, 0));
            string[] items = ["iron-plate", "copper-plate", "steel-plate", "stone", "coal", "wood"];
            for (int i = 0; i < items.Length; i++)
                rig.Supply(node, items[i], new Point(-500 + (200 * i), 400));
            rig.Layout();

            float run = node.InputTabs.Sum(t => t.Width) + (TokenBridge.Current.Space15 * (node.InputTabs.Count - 1));
            Assert.True(node.Width >= run + 24, $"{node.Width} vs {run}");
        }

        [AvaloniaFact]
        public void ShortPull_TurnsTheTabErrorAndTrailsAShortBadge() {
            using NetworkRig rig = NetworkRig.Create();
            Network network = rig.Train("Main");
            NetworkNodeElement loader = rig.Node(network, new Point(-300, 0));
            NetworkNodeElement unloader = rig.Node(network, new Point(300, 0));
            LinkElement supply = rig.Supply(loader, "iron-plate", new Point(-300, 300), 6);
            LinkElement pull = rig.Pull(unloader, "iron-plate", new Point(300, -300), 6);
            rig.Layout();
            ItemTabElement tab = Assert.Single(unloader.OutputTabs);
            Assert.NotEqual(TokenBridge.Current.Error, tab.TabGeometry().Stroke);
            Assert.Null(unloader.Badge());

            rig.WantManual(pull, 10);
            rig.Settle();
            rig.Layout();

            Assert.Equal(TokenBridge.Current.Error, tab.TabGeometry().Stroke);
            Assert.Equal(TokenBridge.Current.Error, tab.RateText.Color);
            Assert.Equal("Short", unloader.Badge()!.Value.Text);
            Point centre = unloader.LocalToGraph(new Point(0, 0));
            SKRect detail = unloader.Texts.First(t => t.Role == NodeTextRole.Detail).Rect;
            Assert.Equal(centre.Y + detail.MidY, unloader.BadgeRect().MidY, 1);
            Assert.True(unloader.BadgeRect().Right <= centre.X + (unloader.Width / 2f));
            Assert.False(loader.Badge().HasValue);
        }

        private static (NetworkRig Rig, NetworkNodeElement Node, BaseNodeElement Supplier) DragRig(NetworkKind kind, string item) {
            NetworkRig rig = NetworkRig.Create();
            NetworkNodeElement node = rig.Node(kind == NetworkKind.Train ? rig.Train("Main") : rig.Bots("Air"), new Point(0, 0));
            NodeId id = rig.Viewer.Session.Editor.CreateSupplierNode(rig.Pair(item), new Point(0, 350));
            BaseNodeElement supplier = rig.Viewer.NodeElementDictionary[id];
            rig.Layout();
            return (rig, node, supplier);
        }

        private static Avalonia.Point TabScreen(NetworkRig rig, BaseNodeElement owner, LinkType type) {
            ItemTabElement tab = owner.SubElements.OfType<ItemTabElement>().First(t => t.LinkType == type);
            return rig.Control.Viewport.GraphToScreen(owner.LocalToGraph(tab.Location));
        }

        [AvaloniaFact]
        public void DropTarget_AnAcceptingNodeShowsTheAccentBorderWashAndArmedTab() {
            (NetworkRig rig, NetworkNodeElement node, BaseNodeElement supplier) = DragRig(NetworkKind.Train, "iron-plate");
            using (rig) {
                CanvasTokens tokens = TokenBridge.Current;
                Assert.False(node.IsDropTarget);

                LinkDrag drag = rig.Fx.DragFrom(TabScreen(rig, supplier, LinkType.Output)).To(rig.Screen(0, 0));
                rig.Layout();

                Assert.True(node.IsDropTarget);
                RingGeometry ring = node.BorderRing();
                Assert.Equal(2f, ring.StrokeWidth);
                Assert.Equal(tokens.Accent, ring.Color);
                ItemTabElement armed = rig.Viewer.Context.ArmedTab!;
                Assert.Equal(LinkType.Input, armed.LinkType);
                Assert.Equal(22f, armed.TabGeometry().Rect.Width);
                Assert.Equal(22f, armed.TabGeometry().Rect.Height);
                Assert.True(armed.Location.Y > 0);
                Assert.Equal(tokens.Accent, armed.TabGeometry().Stroke);

                using SKSurface surface = rig.Paint();
                SKRect card = node.TypeStripRect();
                PixelColors.AssertClose(PixelColors.Over(tokens.AccentSoft, tokens.ControlBackground), rig.Pixel(surface, card.Right + 4, card.Bottom - 3));

                drag.Release();
                rig.Layout();
                Assert.False(node.IsDropTarget);
                Assert.Single(node.InputTabs);
            }
        }

        [AvaloniaFact]
        public void DropTarget_ACargoItemDraggedOverASiloNeitherThrowsNorLosesTheLanding() {
            using NetworkRig rig = NetworkRig.Create();
            rig.Graph.NetworkFigures = new NetworkFigures(null, null, null, null, 1_000_000d, true);
            IRocketSilo silo = rig.Cache.RocketSilos.Values.First();
            NodeId siloId = rig.Viewer.Session.Editor.CreateRocketSiloNode(new RecipeQualityPair(rig.Cache.Recipes[silo.FixedRecipe!], rig.Cache.DefaultQuality!), new Point(0, 0));
            BaseNodeElement siloElement = rig.Viewer.NodeElementDictionary[siloId];
            ItemQualityPair cargo = rig.Cache.Items.Values.Where(i => i is not IFluid && i.IsLaunchable).Select(i => new ItemQualityPair(i, rig.Cache.DefaultQuality!))
                .First(pair => siloElement.ViewModel.CanTakeInput(pair) && !siloElement.ViewModel.Inputs.Contains(pair));
            NodeId supplierId = rig.Viewer.Session.Editor.CreateSupplierNode(cargo, new Point(0, 350));
            BaseNodeElement supplier = rig.Viewer.NodeElementDictionary[supplierId];
            rig.Layout();

            LinkDrag drag = rig.Fx.DragFrom(TabScreen(rig, supplier, LinkType.Output)).To(rig.Screen(0, 0));
            rig.Layout();

            Assert.Same(siloElement, rig.Viewer.Context.DropTarget);
            Assert.NotNull(siloElement.GetInputLineItemTab(cargo));
            drag.Release();
            rig.Layout();
        }

        [AvaloniaFact]
        public void DropTarget_AnInputDraggedBackPreviewsTheTopEdge() {
            NetworkRig rig = NetworkRig.Create();
            using (rig) {
                NetworkNodeElement node = rig.Node(rig.Train("Main"), new Point(0, 0));
                rig.Supply(node, "iron-plate", new Point(-300, 350));
                NodeId consumerId = rig.Viewer.Session.Editor.CreateConsumerNode(rig.Pair("iron-plate"), new Point(0, -350));
                BaseNodeElement consumer = rig.Viewer.NodeElementDictionary[consumerId];
                rig.Layout();

                rig.Fx.DragFrom(TabScreen(rig, consumer, LinkType.Input)).To(rig.Screen(0, 0));
                rig.Layout();

                Assert.True(node.IsDropTarget);
                ItemTabElement armed = rig.Viewer.Context.ArmedTab!;
                Assert.Equal(LinkType.Output, armed.LinkType);
                Assert.True(armed.Location.Y < 0);
            }
        }

        [AvaloniaFact]
        public void DropTarget_BotsRefuseFluidsAndSayWhy() {
            (NetworkRig rig, NetworkNodeElement node, BaseNodeElement supplier) = DragRig(NetworkKind.Bots, "water");
            using (rig) {
                rig.Fx.DragFrom(TabScreen(rig, supplier, LinkType.Output)).To(rig.Screen(0, 0));
                rig.Layout();

                Assert.False(node.IsDropTarget);
                Assert.Null(rig.Viewer.Context.ArmedTab);
                Assert.Contains(node.GetToolTips(new Point(0, 0)), t => t.Text == "Robots can’t carry fluids.");
            }
        }

        [AvaloniaFact]
        public void DropTarget_AnItemTheNetworkLacksIsRefusedByName() {
            NetworkRig rig = NetworkRig.Create();
            using (rig) {
                NetworkNodeElement node = rig.Node(rig.Train("Main"), new Point(0, 0));
                rig.Supply(node, "iron-plate", new Point(-300, 350));
                NodeId consumerId = rig.Viewer.Session.Editor.CreateConsumerNode(rig.Pair("copper-plate"), new Point(0, -350));
                BaseNodeElement consumer = rig.Viewer.NodeElementDictionary[consumerId];
                rig.Layout();

                rig.Fx.DragFrom(TabScreen(rig, consumer, LinkType.Input)).To(rig.Screen(0, 0));
                rig.Layout();

                Assert.False(node.IsDropTarget);
                Assert.Contains(node.GetToolTips(new Point(0, 0)), t => t.Text == "Main doesn’t carry Copper plate.");
            }
        }

        private static (NetworkRig Rig, NetworkNodeElement Loader, NetworkNodeElement Puller) PullRig(params string[] pulled) {
            NetworkRig rig = NetworkRig.Create();
            Network network = rig.Train("Main");
            NetworkNodeElement loader = rig.Node(network, new Point(-300, 0));
            NetworkNodeElement puller = rig.Node(network, new Point(300, 0));
            rig.Supply(loader, "iron-plate", new Point(-300, 300));
            rig.Supply(loader, "copper-plate", new Point(-100, 300));
            for (int i = 0; i < pulled.Length; i++)
                rig.Pull(puller, pulled[i], new Point(200 + (200 * i), -300));
            rig.Layout();
            return (rig, loader, puller);
        }

        [AvaloniaFact]
        public void PullTab_ShowsOnHoverSelectionOrFocusOnly() {
            (NetworkRig rig, _, NetworkNodeElement puller) = PullRig("iron-plate");
            using (rig) {
                Assert.Null(puller.PullTab);

                rig.Viewer.Context.HoveredNode = puller;
                rig.Layout();
                ItemTabElement pull = puller.PullTab!;
                Assert.Equal(TabVariant.Pull, pull.Variant);
                Assert.Equal(22f, pull.TabGeometry().Rect.Width);
                Assert.Equal(22f, pull.TabGeometry().Rect.Height);
                Assert.NotNull(pull.TabGeometry().Dash);
                Assert.Equal(TokenBridge.Current.NodeTabBorder, pull.TabGeometry().Stroke);
                Assert.Equal(0, pull.TabGeometry().Fill.Alpha);

                rig.Viewer.Context.HoveredNode = null;
                rig.Layout();
                Assert.Null(puller.PullTab);

                puller.Highlighted = true;
                rig.Layout();
                Assert.NotNull(puller.PullTab);
                puller.Highlighted = false;
                puller.ShowsKeyboardFocus = true;
                rig.Layout();
                Assert.NotNull(puller.PullTab);
            }
        }

        [AvaloniaFact]
        public void PullTab_SitsLastOnTheOutputEdgeSixPointsAfterTheLastTab() {
            (NetworkRig rig, _, NetworkNodeElement puller) = PullRig("iron-plate");
            using (rig) {
                rig.Viewer.Context.HoveredNode = puller;
                rig.Layout();
                ItemTabElement pull = puller.PullTab!;
                ItemTabElement last = puller.OutputTabs[^1];

                Assert.Equal(last.Location.Y, pull.Location.Y);
                float gap = (pull.Location.X - (pull.Width / 2f)) - (last.Location.X + (last.Width / 2f));
                Assert.InRange(gap, 5, 7);
                Assert.Equal("Pull an item from Main", pull.GetToolTips(new Point(0, 0)).First().Text);
            }
        }

        [AvaloniaFact]
        public void PullTab_FadesOverTheHoverDurationUnlessMotionIsReduced() {
            (NetworkRig rig, _, NetworkNodeElement puller) = PullRig("iron-plate");
            using (rig) {
                TimeSpan now = TimeSpan.FromSeconds(10);
                rig.Viewer.Context.MotionClock = () => now;
                bool previous = Foreman.Mac.Kit.Motion.ReduceMotion;
                try {
                    Foreman.Mac.Kit.Motion.ReduceMotion = false;
                    rig.Viewer.Context.HoveredNode = puller;
                    rig.Layout();
                    Assert.Equal(0f, puller.PullTabOpacity);

                    now += Foreman.Mac.Kit.Motion.HoverDuration / 2;
                    rig.Layout();
                    Assert.InRange(puller.PullTabOpacity, 0.4f, 0.6f);

                    now += Foreman.Mac.Kit.Motion.HoverDuration;
                    rig.Layout();
                    Assert.Equal(1f, puller.PullTabOpacity);

                    rig.Viewer.Context.HoveredNode = null;
                    rig.Layout();
                    now += TimeSpan.FromMilliseconds(10);
                    rig.Layout();
                    Assert.True(puller.PullTabOpacity < 1f);
                    Assert.Null(puller.PullTab);

                    now += Foreman.Mac.Kit.Motion.HoverDuration * 2;
                    rig.Layout();
                    Assert.Equal(0f, puller.PullTabOpacity);
                    Assert.DoesNotContain(puller.SubElements, e => e is ItemTabElement { Variant: TabVariant.Pull });

                    Foreman.Mac.Kit.Motion.ReduceMotion = true;
                    rig.Viewer.Context.HoveredNode = puller;
                    rig.Layout();
                    Assert.Equal(1f, puller.PullTabOpacity);
                } finally {
                    Foreman.Mac.Kit.Motion.ReduceMotion = previous;
                }
            }
        }

        [AvaloniaFact]
        public void PullTab_NeedsRegularDetailZoomAndAnUnpulledItem() {
            (NetworkRig rig, _, NetworkNodeElement puller) = PullRig("iron-plate");
            using (rig) {
                rig.Viewer.Context.HoveredNode = puller;
                rig.Control.Viewport.ViewScale = 0.49f;
                rig.Layout();
                Assert.Null(puller.PullTab);

                rig.Control.Viewport.ViewScale = 0.5f;
                rig.Layout();
                Assert.NotNull(puller.PullTab);

                rig.Viewer.Context.LevelOfDetail = LevelOfDetail.Low;
                rig.Layout();
                Assert.Null(puller.PullTab);
            }

            (NetworkRig all, _, NetworkNodeElement full) = PullRig("iron-plate", "copper-plate");
            using (all) {
                all.Viewer.Context.HoveredNode = full;
                all.Layout();
                Assert.Null(full.PullTab);
                Assert.DoesNotContain(full.BuildRightClickMenu(), e => e.Caption == "Pull Item…");
            }
        }

        [AvaloniaFact]
        public void PullTab_ClickAndMenuRaiseTheContextCallbacks() {
            (NetworkRig rig, _, NetworkNodeElement puller) = PullRig("iron-plate");
            using (rig) {
                NetworkNode? pulled = null;
                Network? shown = null;
                rig.Viewer.Context.PullItemRequested = node => pulled = node;
                rig.Viewer.Context.ShowNetworkRequested = network => shown = network;
                rig.Viewer.Context.HoveredNode = puller;
                rig.Layout();
                ItemTabElement pull = puller.PullTab!;

                rig.Fx.MoveAndClickAt(rig.Control.Viewport.GraphToScreen(puller.LocalToGraph(pull.Location)));
                Assert.Same(rig.Domain(puller), pulled);

                pulled = null;
                List<MenuEntry> menu = puller.BuildRightClickMenu();
                MenuEntry pullEntry = menu.Single(e => e.Caption == "Pull Item…");
                MenuEntry showEntry = menu.Single(e => e.Caption == "Show Network");
                Assert.True(menu.IndexOf(pullEntry) < menu.IndexOf(showEntry));
                pullEntry.Invoke!();
                showEntry.Invoke!();
                Assert.Same(rig.Domain(puller), pulled);
                Assert.Equal("Main", shown!.Name);
            }
        }

        [AvaloniaFact]
        public void VoiceOver_NodesTabsAndThePullTabCarryTheDesignerNames() {
            NetworkRig rig = NetworkRig.CreateWithTrainData();
            using (rig) {
                Network network = rig.Train("Main");
                NetworkNodeElement loader = rig.Node(network, new Point(-300, 0));
                NetworkNodeElement puller = rig.Node(network, new Point(300, 0));
                LinkElement supply = rig.Supply(loader, "iron-plate", new Point(-300, 300), 30);
                LinkElement pull = rig.Pull(puller, "iron-plate", new Point(300, -300), 6);
                rig.WantManual(pull, 10);
                rig.Settle();
                rig.Layout();

                Assert.StartsWith("Train node, Main, loads Iron plate", loader.AutomationName);
                Assert.StartsWith("Train node, Main, unloads Iron plate", puller.AutomationName);
                Assert.EndsWith(", short of Iron plate", puller.AutomationName);
                Assert.EndsWith("Pull Item", loader.AutomationHelpText);
                Assert.DoesNotContain("Pull Item", puller.AutomationHelpText);
                Assert.Equal("Iron plate, 30 per second in", loader.InputTabs.Single().AutomationName);
                Assert.Equal("Iron plate, 6 per second out, short by 4 per second", puller.OutputTabs.Single().AutomationName);

                rig.Viewer.Context.HoveredNode = loader;
                rig.Layout();
                Assert.Equal("Pull an item from Main", loader.PullTab!.AutomationName);
                Assert.Contains(loader.ItemTabs, t => t.Variant == TabVariant.Pull);

                NetworkNodeElement bot = rig.Node(rig.Bots("Air"), new Point(0, 600));
                rig.Supply(bot, "iron-plate", new Point(-100, 900));
                rig.Pull(bot, "iron-plate", new Point(100, 300));
                rig.Layout();
                Assert.Equal("Bot node, Air, takes in Iron plate, gives out Iron plate", bot.AutomationName);
            }
        }

        [AvaloniaFact]
        public void VoiceOver_NetworkLinksAppendTheKindAndNetwork() {
            using NetworkRig rig = NetworkRig.CreateWithTrainData();
            Network network = rig.Train("Main");
            NetworkNodeElement loader = rig.Node(network, new Point(-300, 0));
            NetworkNodeElement puller = rig.Node(network, new Point(300, 0));
            rig.Supply(loader, "iron-plate", new Point(-300, 300), 6);
            LinkElement pull = rig.Pull(puller, "iron-plate", new Point(300, -300), 6);
            rig.WantManual(pull, 10);
            rig.Settle();
            rig.Layout();

            Assert.Contains(", train, Main", pull.AutomationName);
            Assert.Contains(", short by 4 per second", pull.AutomationName);
        }

        [AvaloniaFact]
        public void LinkEnds_NetworkNodesNeverLinkToEachOther() {
            using NetworkRig rig = NetworkRig.Create();
            Network network = rig.Train();
            NetworkNodeElement a = rig.Node(network, new Point(0, 0));
            NetworkNodeElement b = rig.Node(network, new Point(400, 0));
            rig.Supply(a, "iron-plate", new Point(0, 300));
            rig.Layout();

            Assert.True(rig.Domain(a).CanGiveOutput(rig.Pair("iron-plate")));
            Assert.False(LinkChecker.IsPossibleConnection(rig.Pair("iron-plate"), a.ViewModel, b.ViewModel, rig.Viewer.Session));
        }
    }
}
