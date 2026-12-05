using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Mac.Canvas;
using Foreman.Mac.Canvas.Elements;
using Foreman.Mac.Canvas.KitSkia;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.Views.Networks;
using Foreman.Mac.Views.Sheets;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using SkiaSharp;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.Mac.UiTests.Canvas {
    public class SiloNodeTests {
        private const string LaunchCapTip = "Nothing flows out of a silo with cargo.";

        private sealed class Loaded : System.IDisposable {
            public required NetworkRig Rig { get; init; }
            public required RocketSiloNodeElement Silo { get; init; }
            public required RocketSiloNode Domain { get; init; }
            public required ItemQualityPair First { get; init; }
            public required ItemQualityPair Second { get; init; }

            public static Loaded Create() {
                NetworkRig rig = NetworkRig.CreateWithRocketLift();
                RocketSiloNodeElement silo = rig.Silo(new Point(0, 0));
                RocketSiloNode domain = rig.SiloDomain(silo);
                ItemQualityPair first = rig.CargoItem(silo, 0), second = rig.CargoItem(silo, 1);
                rig.Load(silo, first, new Point(-200, 400), domain.ItemsPerRocket(first) * 0.005);
                rig.Load(silo, second, new Point(200, 400), domain.ItemsPerRocket(second) * 0.005);
                rig.Layout();
                return new Loaded { Rig = rig, Silo = silo, Domain = domain, First = first, Second = second };
            }

            public void Dispose() => Rig.Dispose();
        }

        private static SKRect Rect(ItemTabElement tab) => tab.TabGeometry().Rect;

        [AvaloniaFact]
        public void SiloNode_NoCargo() {
            using NetworkRig rig = NetworkRig.CreateWithRocketLift();
            RocketSiloNodeElement silo = rig.Silo(new Point(0, 0));
            RocketSiloNode domain = rig.SiloDomain(silo);
            var recipe = (RecipeNodeElement)rig.Viewer.NodeElementDictionary[rig.Viewer.Session.Editor.CreateRecipeNode(domain.BaseRecipe, new Point(600, 0))];
            rig.Settle();
            rig.Layout();

            Assert.Equal(recipe.Width, silo.Width);
            Assert.Equal(recipe.Height, silo.Height);
            Assert.Equal(recipe.NodeName, silo.NodeName);
            Assert.Equal(recipe.TypeStripColor, silo.TypeStripColor);
            Assert.Equal(recipe.Texts, silo.Texts);
            Assert.Equal(recipe.InputTabs.Select(t => (t.Item, t.RateText.Text, t.Width)), silo.InputTabs.Select(t => (t.Item, t.RateText.Text, t.Width)));
            Assert.Equal(recipe.OutputTabs.Select(t => (t.Item, t.RateText.Text, t.Width)), silo.OutputTabs.Select(t => (t.Item, t.RateText.Text, t.Width)));
            Assert.Equal(recipe.AutomationName, silo.AutomationName);
            Assert.Equal(recipe.AutomationHelpText, silo.AutomationHelpText);
            Assert.Null(silo.LaunchCap);
            Assert.Empty(silo.CargoTabs);
            Assert.Equal(silo.InputTabs, silo.PartTabs);
            Assert.Null(silo.RocketsText);
        }

        [AvaloniaFact]
        public void SiloNode_Cargo() {
            using Loaded fx = Loaded.Create();
            RocketSiloNodeElement silo = fx.Silo;
            CanvasTokens tokens = TokenBridge.Current;

            Assert.Equal("Rocket launch", silo.NodeName);
            Assert.Empty(silo.OutputTabs);
            ItemTabElement cap = silo.LaunchCap!;
            Assert.Equal(TabVariant.LaunchCap, cap.Variant);
            SKRect circle = Rect(cap);
            Assert.Equal(22f, circle.Width);
            Assert.Equal(22f, circle.Height);
            Assert.Equal(silo.Location.X, circle.MidX, 0.5);
            Assert.Equal(silo.Location.Y - (silo.Height / 2f) - tokens.NodeTabOverhang, circle.Top, 0.5);
            Assert.DoesNotContain(cap, silo.OutputTabs);
            Assert.DoesNotContain(cap, silo.InputTabs);

            Assert.Equal(2, silo.CargoTabs.Count);
            Assert.True(silo.CargoTabs.Select(t => t.Item).ToHashSet().SetEquals([fx.First, fx.Second]));
            Assert.NotEmpty(silo.PartTabs);
            Assert.Equal(silo.PartTabs.Count + 2, silo.InputTabs.Count);
            float lastPart = silo.PartTabs.Max(t => Rect(t).Right), firstCargo = silo.CargoTabs.Min(t => Rect(t).Left);
            Assert.InRange(firstCargo - lastPart, 15f, 17f);
            Assert.All(silo.PartTabs, t => Assert.True(Rect(t).Right <= firstCargo));
            for (int i = 1; i < silo.PartTabs.Count; i++)
                Assert.InRange(Rect(silo.PartTabs[i]).Left - Rect(silo.PartTabs[i - 1]).Right, 5f, 7f);

            ItemTabElement cargo = silo.CargoTabs.Single(t => t.Item == fx.First);
            int perRocket = fx.Domain.ItemsPerRocket(fx.First);
            Assert.Equal(perRocket, cargo.CargoPerRocket);
            Assert.True(cargo.ShowsCargoSegment);
            Assert.Equal(perRocket.ToString(DisplayCulture.Format), cargo.CargoText);
            Assert.Equal(1, cargo.CargoDivider.Width);
            Assert.Equal(14, cargo.CargoDivider.Height);
            Assert.Equal(10, cargo.CargoIconRect.Width);
            Assert.Equal(10, cargo.CargoIconRect.Height);
            Assert.True(cargo.CargoIconRect.Left > cargo.CargoDivider.Right);
            Assert.Equal(2f, ItemTabElement.CargoGlyphStroke);
            Assert.Equal(10, cargo.CargoTextNode.Size);
            Assert.Equal(600, cargo.CargoTextNode.Weight);
            Assert.Equal(tokens.Text, cargo.CargoTextNode.Color);
            Assert.Equal(tokens.TextSecondary, cargo.CargoGlyphColor);
            Assert.DoesNotContain(silo.PartTabs, t => t.ShowsCargoSegment);
            Assert.InRange(Rect(cargo).Right - (Rect(cargo).MidX + cargo.CargoTextNode.Rect.Right), tokens.Space15, tokens.Space15 + 1);

            Assert.Equal("0.6 rockets/min", silo.RocketsText!.Value.Text);
            Assert.Equal(10, silo.RocketsText.Value.Size);
            Assert.Equal(600, silo.RocketsText.Value.Weight);
            Assert.Equal(tokens.TextSecondary, silo.RocketsText.Value.Color);
            Assert.Equal((silo.Width / 2f) - tokens.NodeInsetSide, silo.RocketsText.Value.Rect.Right, 0.5);

            Assert.Equal("Launches 0.6 rockets/min. " + LaunchCapTip, silo.LaunchCapTooltip);
            string lift = NetworkText.Weight(fx.Domain.MyGraph.NetworkFigures.RocketLiftWeight!.Value);
            string each = NetworkText.Weight(((IItem)fx.First.Item!).Weight);
            string[] tip = silo.GetToolTips(cargo.LocalToGraph(new Point(0, 0))).Select(t => t.Text!).First(t => t.StartsWith("Cargo:", System.StringComparison.Ordinal)).Split('\n');
            Assert.Equal($"Cargo: {fx.First.FriendlyName}, {NodeCardPainter.Rate(fx.Domain.GetConsumeRate(fx.First), fx.Rig.Viewer.Context.RateUnit)} in", tip[0]);
            Assert.Equal($"{perRocket} per rocket ({each} each, {lift} lift)", tip[1]);
            var capCentre = new Point((int)circle.MidX, (int)circle.MidY);
            Assert.Contains(silo.GetToolTips(capCentre), t => t.Text == silo.LaunchCapTooltip);
            Assert.True(silo.ContainsPoint(new Point(capCentre.X, (int)circle.Top + 1)));
        }

        [AvaloniaFact]
        public void SiloNode_CargoSegmentHidesForDetailAndZoom() {
            using Loaded fx = Loaded.Create();
            ItemTabElement cargo = fx.Silo.CargoTabs[0];
            Assert.True(cargo.ShowsCargoSegment);

            fx.Rig.Viewer.Context.LevelOfDetail = LevelOfDetail.Low;
            fx.Rig.Layout();
            Assert.False(cargo.ShowsCargoSegment);
            Assert.Null(fx.Silo.RocketsText);

            fx.Rig.Viewer.Context.LevelOfDetail = LevelOfDetail.Medium;
            fx.Rig.Control.Viewport.ViewScale = 0.49f;
            fx.Rig.Layout();
            Assert.False(cargo.ShowsCargoSegment);

            fx.Rig.Control.Viewport.ViewScale = 1f;
            fx.Rig.Layout();
            Assert.True(cargo.ShowsCargoSegment);
        }

        [AvaloniaFact]
        public void SiloNode_OverConstrained() {
            using Loaded fx = Loaded.Create();
            RocketSiloNode domain = fx.Domain;
            Assert.True(domain.CycleSeconds > 0);
            foreach (ItemQualityPair pair in new[] { fx.First, fx.Second })
                fx.Rig.Viewer.Session.Editor.SetCargoRate(fx.Silo.ViewModel.Id, pair, RateType.Manual, domain.ItemsPerRocket(pair) / domain.CycleSeconds);
            BaseNodeController controller = fx.Rig.Viewer.Session.Editor.RequestNodeController(fx.Silo.ViewModel.Id)!;
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(1);
            foreach (ItemQualityPair pair in new[] { fx.First, fx.Second })
                foreach (NodeLink link in domain.InputLinks.Where(l => l.Item == pair))
                    link.ThroughputPerSec = domain.ItemsPerRocket(pair) / domain.CycleSeconds / 2;
            fx.Rig.Settle();
            fx.Rig.Layout();
            CanvasTokens tokens = TokenBridge.Current;

            SiloCount count = fx.Rig.Graph.NetworkCounts.For(domain)!;
            Assert.True(count.IsOverConstrained);
            Assert.Equal(1, count.FixedSilos);
            Assert.Contains(fx.Silo.Texts, t => t.Role == NodeTextRole.Chip && t.Text == "Fixed 1");
            Assert.Equal("Short", fx.Silo.Badge()!.Value.Text);
            Assert.All(fx.Silo.CargoTabs, t => Assert.Equal(tokens.Error, t.TabGeometry().Stroke));
            Assert.All(fx.Silo.PartTabs, t => Assert.NotEqual(tokens.Error, t.TabGeometry().Stroke));
            Assert.Equal(NetworkText.Rockets(count.RocketsPerMinute), fx.Silo.RocketsText!.Value.Text);
            Assert.True(count.RocketsPerMinute < count.WantedRocketsPerMinute);
            Assert.EndsWith(", fixed 1, short", fx.Silo.AutomationName);
        }

        private static (NetworkRig Rig, RocketSiloNodeElement Silo, RocketSiloNode Domain, List<NodeId> Consumers) WithPartLinks(int links) {
            NetworkRig rig = NetworkRig.CreateWithRocketLift();
            RocketSiloNodeElement silo = rig.Silo(new Point(0, 0));
            RocketSiloNode domain = rig.SiloDomain(silo);
            ItemQualityPair part = domain.Outputs.Single();
            var consumers = new List<NodeId>();
            for (int i = 0; i < links; i++) {
                NodeId consumer = rig.Viewer.Session.Editor.CreateConsumerNode(part, new Point(-300 + (i * 600), -300));
                rig.Connect(silo.ViewModel.Id, consumer, part, 1);
                consumers.Add(consumer);
            }
            rig.Layout();
            return (rig, silo, domain, consumers);
        }

        private static AlertSheet Alert(NetworkRig rig) {
            Dispatcher.UIThread.RunJobs();
            return Assert.IsType<AlertSheet>(SheetHost.For(rig.Fx.Window).Content);
        }

        private static (Task<bool> Task, AlertSheet Sheet) Ask(NetworkRig rig, RocketSiloNode domain) {
            Task<bool> task = rig.Control.ConfirmLoadCargo(domain);
            return (task, Alert(rig));
        }

        [AvaloniaFact]
        public async Task SiloNode_LoadCargoAlert_OneLinkReadsTheConsumerAndReturnLoads() {
            (NetworkRig rig, _, RocketSiloNode domain, List<NodeId> consumers) = WithPartLinks(1);
            using (rig) {
                string consumerName = rig.Viewer.NodeElementDictionary[consumers[0]].NodeName;
                (Task<bool> task, AlertSheet sheet) = Ask(rig, domain);

                Assert.Equal("Load cargo into this silo?", sheet.FrameControl.Headline);
                Assert.Equal($"A silo with cargo uses its rocket parts itself, so the link from Rocket part to “{consumerName}” is deleted.", sheet.FrameControl.InformativeText);
                Assert.Equal(["Cancel", "Load Cargo"], sheet.Buttons!.Items.Cast<Avalonia.Controls.Button>().Select(b => b.Content));
                Assert.Same(sheet.YesButtonControl, sheet.Buttons.ResolveDefaultButton());
                Assert.False(task.IsCompleted);

                CanvasKeys.KeyDownOn(sheet.YesButtonControl, Key.Return);
                Dispatcher.UIThread.RunJobs();
                Assert.True(await task);
                Assert.Empty(domain.OutputLinks);
            }
        }

        [AvaloniaFact]
        public async Task SiloNode_LoadCargoAlert_SeveralLinksCountThemAndEscapeCancels() {
            (NetworkRig rig, _, RocketSiloNode domain, _) = WithPartLinks(2);
            using (rig) {
                (Task<bool> task, AlertSheet sheet) = Ask(rig, domain);

                Assert.Equal("A silo with cargo uses its rocket parts itself, so the 2 links from Rocket part are deleted.", sheet.FrameControl.InformativeText);

                CanvasKeys.KeyDownOn(sheet.YesButtonControl, Key.Escape);
                Dispatcher.UIThread.RunJobs();
                Assert.False(await task);
                Assert.Equal(2, domain.OutputLinks.Count);
            }
        }

        [AvaloniaFact]
        public async Task SiloNode_LoadCargoAlert_NoPartLinksMeansNoAlert() {
            using NetworkRig rig = NetworkRig.CreateWithRocketLift();
            RocketSiloNodeElement silo = rig.Silo(new Point(0, 0));
            Task<bool> task = rig.Control.ConfirmLoadCargo(rig.SiloDomain(silo));
            Dispatcher.UIThread.RunJobs();

            Assert.True(task.IsCompleted);
            Assert.True(await task);
            Assert.Null(SheetHost.For(rig.Fx.Window).Content);
        }

        private static (BaseNodeElement Supplier, ItemQualityPair Cargo) CargoSupplier(NetworkRig rig, RocketSiloNodeElement silo) {
            ItemQualityPair cargo = rig.CargoItem(silo, 0);
            NodeId supplierId = rig.Viewer.Session.Editor.CreateSupplierNode(cargo, new Point(0, 300));
            rig.Layout();
            return (rig.Viewer.NodeElementDictionary[supplierId], cargo);
        }

        private static Avalonia.Point OutputTab(NetworkRig rig, BaseNodeElement owner) {
            ItemTabElement tab = owner.SubElements.OfType<ItemTabElement>().First(t => t.LinkType == LinkType.Output);
            return rig.Control.Viewport.GraphToScreen(owner.LocalToGraph(tab.Location));
        }

        [AvaloniaFact]
        public void SiloNode_LoadCargoAlert_DroppingTheFirstCargoAsksThenDeletesPartLinksAndLinks() {
            (NetworkRig rig, RocketSiloNodeElement silo, RocketSiloNode domain, _) = WithPartLinks(1);
            using (rig) {
                (BaseNodeElement supplier, ItemQualityPair cargo) = CargoSupplier(rig, silo);

                rig.Fx.DragFrom(OutputTab(rig, supplier)).To(rig.Screen(0, 0)).Release();
                AlertSheet sheet = Alert(rig);
                Assert.Empty(domain.InputLinks);
                Assert.Single(domain.OutputLinks);

                CanvasKeys.KeyDownOn(sheet.YesButtonControl, Key.Return);
                Dispatcher.UIThread.RunJobs();
                rig.Layout();

                Assert.Empty(domain.OutputLinks);
                Assert.True(domain.HasCargo);
                Assert.Equal([cargo], domain.CargoItems);
                Assert.NotNull(silo.LaunchCap);
            }
        }

        [AvaloniaFact]
        public void SiloNode_LoadCargoAlert_CancelCreatesNoLink() {
            (NetworkRig rig, RocketSiloNodeElement silo, RocketSiloNode domain, _) = WithPartLinks(1);
            using (rig) {
                (BaseNodeElement supplier, _) = CargoSupplier(rig, silo);

                rig.Fx.DragFrom(OutputTab(rig, supplier)).To(rig.Screen(0, 0)).Release();
                AlertSheet sheet = Alert(rig);
                CanvasKeys.KeyDownOn(sheet.YesButtonControl, Key.Escape);
                Dispatcher.UIThread.RunJobs();
                rig.Layout();

                Assert.False(domain.HasCargo);
                Assert.Single(domain.OutputLinks);
                Assert.Null(silo.LaunchCap);
            }
        }

        [AvaloniaFact]
        public void SiloNode_RemovingTheLastCargoRestoresAnUnlinkedPartOutputTab() {
            using Loaded fx = Loaded.Create();
            foreach (LinkId id in fx.Silo.ViewModel.InputLinks.Where(l => l.Item == fx.First || l.Item == fx.Second).Select(l => l.Id).ToList())
                fx.Rig.Viewer.Session.Editor.DeleteLink(id);
            fx.Rig.Layout();

            Assert.False(fx.Domain.HasCargo);
            Assert.Null(fx.Silo.LaunchCap);
            Assert.Empty(fx.Silo.CargoTabs);
            ItemTabElement output = Assert.Single(fx.Silo.OutputTabs);
            Assert.Equal(fx.Domain.Outputs.Single(), output.Item);
            Assert.Empty(output.Links);
            Assert.Equal("Rocket part", fx.Silo.NodeName);
        }

        [AvaloniaFact]
        public void SiloNode_LeftoverPartLinksDrawNoOutputTab() {
            (NetworkRig rig, RocketSiloNodeElement silo, RocketSiloNode domain, _) = WithPartLinks(1);
            using (rig) {
                rig.Load(silo, rig.CargoItem(silo, 0), new Point(0, 300), 1);
                rig.Layout();

                Assert.True(domain.HasCargo);
                Assert.Single(domain.OutputLinks);
                Assert.Empty(silo.OutputTabs);
                Assert.DoesNotContain(silo.SubElements.OfType<ItemTabElement>(), t => t.LinkType == LinkType.Output && t.Variant == TabVariant.Item);
            }
        }

        [AvaloniaFact]
        public void VoiceOver_SiloCanvas() {
            using Loaded fx = Loaded.Create();
            RocketSiloNodeElement silo = fx.Silo;
            string count = NodeCardPainter.Count(fx.Domain.ActualSetValue, fx.Rig.Viewer.Context.RoundAssemblerCount);
            string names = NetworkText.ItemList(silo.CargoTabs.Select(t => t.Item.FriendlyName!));
            string building = fx.Domain.SelectedAssembler.FriendlyName!;
            Assert.Equal($"Rocket launch, {count} {building}s, 0.6 rockets per minute, cargo {names}", silo.AutomationName);

            ItemTabElement cargo = silo.CargoTabs[0];
            string rate = NodeCardPainter.Number(fx.Domain.GetConsumeRate(cargo.Item));
            Assert.Equal($"Cargo, {cargo.Item.FriendlyName}, {rate} per second in, {fx.Domain.ItemsPerRocket(cargo.Item)} per rocket", cargo.AutomationName);
            Assert.Equal("Launches 0.6 rockets per minute. " + LaunchCapTip, silo.LaunchCap!.AutomationName);
            Assert.Contains(silo.LaunchCap, silo.ItemTabs);
        }

        [AvaloniaFact]
        public void VoiceOver_SiloCanvas_FixedAndShortSuffixes() {
            using Loaded fx = Loaded.Create();
            BaseNodeController controller = fx.Rig.Viewer.Session.Editor.RequestNodeController(fx.Silo.ViewModel.Id)!;
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(1);
            fx.Rig.Settle();
            fx.Rig.Layout();

            Assert.Contains(", fixed 1", fx.Silo.AutomationName);
        }

        [AvaloniaFact]
        public void VoiceOver_SiloCanvas_NeverSolvedSaysSo() {
            using Loaded fx = Loaded.Create();
            fx.Domain.SolveState = NodeSolveState.NeverSolved;
            fx.Rig.Layout();

            string names = NetworkText.ItemList(fx.Silo.CargoTabs.Select(t => t.Item.FriendlyName!));
            Assert.Equal($"Rocket launch, not yet solved, cargo {names}", fx.Silo.AutomationName);
            Assert.Equal($"Cargo, {fx.Silo.CargoTabs[0].Item.FriendlyName}, not yet solved", fx.Silo.CargoTabs[0].AutomationName);
            Assert.Equal("—", fx.Silo.RocketsText!.Value.Text);
        }
    }
}
