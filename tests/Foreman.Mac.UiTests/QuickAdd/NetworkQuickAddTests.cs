using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Mac.Canvas;
using Foreman.Mac.Canvas.Elements;
using Foreman.Mac.Kit.Composites;
using Foreman.Mac.Services;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.Views.QuickAdd;
using Foreman.Mac.ViewModels;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using DrawingPoint = System.Drawing.Point;

namespace Foreman.Mac.UiTests.QuickAdd {
    public sealed class NetworkQuickAddTests {
        private const int RocketLift = 1_000_000;

        private static string Launchable(NetworkRig rig) => rig.Cache.Items.Values.First(i => i.IsLaunchable).Name;

        private static AddCatalog Catalog(NetworkRig rig) => new(rig.Cache, new AppSettings());

        private static (AddLinkContext Link, BaseNodeElement Origin) DragFrom(NetworkRig rig, string item, bool outputSide) {
            ItemQualityPair pair = rig.Pair(item);
            var editor = rig.Viewer.Session.Editor;
            NodeId id = outputSide ? editor.CreateSupplierNode(pair, new DrawingPoint(0, 600)) : editor.CreateConsumerNode(pair, new DrawingPoint(0, -600));
            BaseNodeElement origin = rig.Viewer.NodeElementDictionary[id];
            return (new AddLinkContext(pair, outputSide ? NewNodeType.Consumer : NewNodeType.Supplier, new FRange(0, 0, true), origin, NodeDirection.Up), origin);
        }

        private static IReadOnlyList<AddCandidate> Search(NetworkRig rig, string query, AddLinkContext? link = null) =>
            Catalog(rig).Search(query, AddScope.All, link, rig.Graph.Networks, rig.Graph);

        private static NetworkRig RigWithNetworks(out Network main, out Network air) {
            NetworkRig rig = NetworkRig.CreateWithRocketLift();
            main = rig.Train("Main");
            air = rig.Bots("Air");
            return rig;
        }

        private static IEnumerable<NetworkNodeElement> Nodes(NetworkRig rig, Network network, int count) =>
            Enumerable.Range(0, count).Select(i => rig.Node(network, new DrawingPoint(-900 + (300 * i), 0)));

        private static PaletteRow[] Rows(Control palette) => [.. palette.GetVisualDescendants().OfType<PaletteRow>()];

        private static QuickAddPalette OpenPalette(NetworkRig rig, string query, AddScope scope = AddScope.All, AddLinkContext? link = null) {
            rig.Control.ShowQuickAdd(new AddRequest(new DrawingPoint(300, 200), scope, link));
            var palette = rig.Control.OpenPalette!;
            ((QuickAddViewModel)palette.DataContext!).Query = query;
            Dispatcher.UIThread.RunJobs();
            return palette;
        }

        private static void SelectRow(QuickAddPalette palette, string label) {
            for (int i = 0; i < 12 && Rows(palette).Single(r => r.IsSelected).Label != label; i++)
                CanvasKeys.KeyDownOn(palette.Search, Key.Down);
            Assert.Equal(label, Rows(palette).Single(r => r.IsSelected).Label);
        }

        private static IBrush Resource(Control scope, string key) {
            Assert.True(scope.TryFindResource(key, scope.ActualThemeVariant, out object? value));
            return (IBrush)(value is Color colour ? new SolidColorBrush(colour) : value)!;
        }

        [AvaloniaFact]
        public void QuickAdd_NetworkRows() {
            using NetworkRig rig = RigWithNetworks(out Network main, out Network air);
            Network empty = rig.Train("Spare");
            _ = Nodes(rig, main, 4).ToList();
            _ = Nodes(rig, air, 1).ToList();

            var palette = OpenPalette(rig, "network");
            PaletteRow[] rows = Rows(palette);

            PaletteRow mainRow = rows.Single(r => r.Label == "Main");
            Assert.Equal("Train network · 4 nodes", mainRow.Kind);
            Assert.Equal("Train network · 4 nodes", Search(rig, "Main").Single(c => c.Network == main).KindLabel);
            Assert.Equal("Bot network · 1 node", Search(rig, "Air").Single(c => c.Network == air).KindLabel);
            Assert.Equal("Train network · No nodes", Search(rig, "Spare").Single(c => c.Network == empty).KindLabel);
            Assert.Contains(Search(rig, "train"), c => c.Kind == AddKind.NewNetwork && c.Name == "New Train Network" && c.KindLabel == "Train network" && c.NewNetworkKind == NetworkKind.Train);
            Assert.Contains(Search(rig, "robot"), c => c.Kind == AddKind.NewNetwork && c.Name == "New Bot Network" && c.KindLabel == "Bot network" && c.NewNetworkKind == NetworkKind.Bots);
            Assert.Contains(Search(rig, "robot"), c => c.Network == air);
            Assert.DoesNotContain(Search(rig, "robot"), c => c.Network == main);
            Assert.DoesNotContain(Search(rig, "Main"), c => c.Kind == AddKind.NewNetwork);

            PaletteRow selected = rows.Single(r => r.IsSelected);
            Border box = selected.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Icon");
            Path glyph = selected.GetVisualDescendants().OfType<Path>().Single(p => p.Name == "PART_Glyph");
            Assert.Equal(22, box.Width);
            Assert.Equal(22, box.Height);
            Assert.Equal(new CornerRadius(5), box.CornerRadius);
            Assert.Equal(new Thickness(1), box.BorderThickness);
            Assert.Equal(14, glyph.Width);
            Assert.Equal(14, glyph.Height);
            Assert.True(glyph.IsVisible);
            Assert.Equal(Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF), ((ISolidColorBrush)box.Background!).Color);
            Assert.Equal(Colors.White, ((ISolidColorBrush)glyph.Stroke!).Color);

            PaletteRow other = rows.First(r => !r.IsSelected);
            Border otherBox = other.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Icon");
            Path otherGlyph = other.GetVisualDescendants().OfType<Path>().Single(p => p.Name == "PART_Glyph");
            Assert.Equal(((ISolidColorBrush)Resource(other, "Foreman.Color.WellBackground")).Color, ((ISolidColorBrush)otherBox.Background!).Color);
            Assert.Equal(((ISolidColorBrush)Resource(other, "Foreman.Color.Border")).Color, ((ISolidColorBrush)otherBox.BorderBrush!).Color);
            Assert.Equal(((ISolidColorBrush)Resource(other, "Foreman.Color.Text")).Color, ((ISolidColorBrush)otherGlyph.Stroke!).Color);
        }

        [AvaloniaFact]
        public void QuickAdd_OutputSideOrder() {
            using NetworkRig rig = RigWithNetworks(out Network main, out Network air);
            _ = Nodes(rig, main, 1).ToList();
            string cargo = Launchable(rig);
            (AddLinkContext plate, _) = DragFrom(rig, cargo, outputSide: true);

            IReadOnlyList<AddCandidate> rows = Search(rig, "", plate);

            List<AddKind> kinds = [.. rows.Select(r => r.Kind)];
            Assert.Equal(kinds.OrderBy(k => k), kinds);
            Assert.Contains(AddKind.Recipe, kinds);
            Assert.DoesNotContain(AddKind.Item, kinds);
            Assert.Equal([air, main], rows.Where(r => r.Kind == AddKind.Network).Select(r => r.Network!));
            Assert.Equal(["New Train Network", "New Bot Network"], rows.Where(r => r.Kind == AddKind.NewNetwork).Select(r => r.Name));
            AddCandidate silo = rows[^1];
            Assert.Equal(AddKind.RocketSilo, silo.Kind);
            Assert.Equal("Rocket silo", silo.Name);
            Assert.Null(silo.Entry);
            Assert.Equal("rocket-part", silo.Recipe!.Name);
            int perRocket = RocketLift / (int)rig.Cache.Items[cargo].Weight;
            Assert.Equal($"Cargo · {perRocket} per rocket", silo.KindLabel);

            (AddLinkContext water, _) = DragFrom(rig, "water", outputSide: true);
            IReadOnlyList<AddCandidate> fluid = Search(rig, "", water);
            Assert.DoesNotContain(fluid, r => r.Network == air);
            Assert.Contains(fluid, r => r.Network == main);
            Assert.DoesNotContain(fluid, r => r.NewNetworkKind == NetworkKind.Bots);
            Assert.Contains(fluid, r => r.NewNetworkKind == NetworkKind.Train);
            Assert.DoesNotContain(fluid, r => r.Kind == AddKind.RocketSilo);
        }

        [AvaloniaFact]
        public void QuickAdd_NetworkOrigin_OffersNoNetworkRows() {
            using NetworkRig rig = RigWithNetworks(out Network main, out _);
            NetworkNodeElement origin = rig.Node(main, new DrawingPoint(-300, 0));
            ItemQualityPair cargo = rig.Pair(Launchable(rig));

            foreach (NewNodeType side in new[] { NewNodeType.Consumer, NewNodeType.Supplier }) {
                var link = new AddLinkContext(cargo, side, new FRange(0, 0, true), origin, NodeDirection.Up);
                IReadOnlyList<AddCandidate> rows = Search(rig, "", link);

                Assert.DoesNotContain(rows, r => r.Kind is AddKind.Network or AddKind.NewNetwork);
            }

            var pull = new AddLinkContext(cargo, NewNodeType.Consumer, new FRange(0, 0, true), origin, NodeDirection.Up);
            Assert.Contains(Search(rig, "", pull), r => r.Kind == AddKind.RocketSilo);
        }

        [AvaloniaFact]
        public void QuickAdd_ManyConsumerRecipes_StillListsNetworkRows() {
            using NetworkRig rig = RigWithNetworks(out _, out _);
            (AddLinkContext plate, _) = DragFrom(rig, "iron-plate", outputSide: true);
            Assert.True(Search(rig, "", plate).Count(r => r.Kind == AddKind.Recipe) > QuickAddPalette.MaxRows);

            var palette = OpenPalette(rig, "", link: plate);

            string[] labels = [.. Rows(palette).Select(r => r.Label ?? "")];
            Assert.Equal(QuickAddPalette.MaxRows, Rows(palette).Count(r => r.Kind?.StartsWith("recipe", StringComparison.Ordinal) == true));
            Assert.Contains("New Train Network", labels);
            Assert.Contains("New Bot Network", labels);
            Assert.Contains("Main", labels);
            Assert.Contains("Air", labels);
        }

        [AvaloniaFact]
        public void QuickAdd_InputSideOnlyCarriers() {
            using NetworkRig rig = RigWithNetworks(out Network main, out Network air);
            Network dry = rig.Train("Dry");
            NetworkNodeElement loader = rig.Node(main, new DrawingPoint(-300, 0));
            rig.Supply(loader, "iron-plate", new DrawingPoint(-300, 300));
            (AddLinkContext plate, _) = DragFrom(rig, "iron-plate", outputSide: false);

            IReadOnlyList<AddCandidate> rows = Search(rig, "", plate);

            AddCandidate carrier = Assert.Single(rows, r => r.Kind == AddKind.Network);
            Assert.Same(main, carrier.Network);
            Assert.Equal("Train network · carries Iron plate", carrier.KindLabel);
            Assert.DoesNotContain(rows, r => r.Network == air || r.Network == dry);
            Assert.DoesNotContain(rows, r => r.Kind is AddKind.NewNetwork or AddKind.RocketSilo);
        }

        [AvaloniaFact]
        public void QuickAdd_NewNetworkNaming() {
            using NetworkRig rig = NetworkRig.Create();

            for (int i = 1; i <= 2; i++) {
                var palette = OpenPalette(rig, "network");
                SelectRow(palette, "New Train Network");
                CanvasKeys.KeyDownOn(palette.Search, Key.Enter);

                Assert.Equal(Enumerable.Range(1, i).Select(n => $"Train network {n}"), rig.Graph.Networks.Select(n => n.Name));
                NetworkNode placed = rig.Graph.Nodes.OfType<NetworkNode>().Last();
                Assert.Equal($"Train network {i}", placed.Network!.Name);
                BaseNodeElement element = rig.Viewer.NodeElementDictionary.Values.Single(e => e.ViewModel.Id.Value == placed.NodeID);
                Assert.Same(element, Assert.Single(rig.Viewer.SelectedNodes));
            }

            var botPalette = OpenPalette(rig, "network");
            SelectRow(botPalette, "New Bot Network");
            CanvasKeys.KeyDownOn(botPalette.Search, Key.Enter);
            Assert.Equal("Bot network 1", rig.Graph.Networks[^1].Name);
        }

        [AvaloniaFact]
        public void QuickAdd_RocketPartRowPlacesSilo() {
            using NetworkRig rig = NetworkRig.CreateWithRocketLift();
            rig.Control.AddRecipeAsync(new DrawingPoint(0, 0));
            var palette = rig.Control.OpenPalette!;
            ((QuickAddViewModel)palette.DataContext!).Query = "rocket part";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Rocket part", Rows(palette).Single().Label);
            Assert.StartsWith("recipe", Rows(palette).Single().Kind);
            CanvasKeys.KeyDownOn(palette.Search, Key.Enter);

            RocketSiloNode silo = Assert.IsType<RocketSiloNode>(Assert.Single(rig.Graph.Nodes));
            Assert.False(silo.HasCargo);
        }

        [AvaloniaFact]
        public void QuickAdd_PlacingLinksTheDraggedEnd() {
            using NetworkRig rig = RigWithNetworks(out Network main, out _);
            (AddLinkContext plate, BaseNodeElement supplier) = DragFrom(rig, "iron-plate", outputSide: true);
            AddCandidate row = Search(rig, "Main", plate).Single(c => c.Network == main);

            rig.Control.PlaceCandidate(row, new AddRequest(new DrawingPoint(0, 0), AddScope.All, plate));

            NetworkNode node = Assert.Single(rig.Graph.Nodes.OfType<NetworkNode>());
            NodeLink link = Assert.Single(rig.Graph.NodeLinks);
            Assert.Same(node, link.ConsumerNode);
            Assert.Equal(supplier.ViewModel.Id.Value, link.SupplierNode.NodeID);
            Assert.Equal(plate.Item, link.Item);
        }

        [AvaloniaFact]
        public void QuickAdd_PlacingOnTheInputSideLinksTheNodeOutput() {
            using NetworkRig rig = RigWithNetworks(out Network main, out _);
            NetworkNodeElement loader = rig.Node(main, new DrawingPoint(-300, 0));
            rig.Supply(loader, "iron-plate", new DrawingPoint(-300, 300));
            (AddLinkContext plate, BaseNodeElement consumer) = DragFrom(rig, "iron-plate", outputSide: false);
            AddCandidate row = Search(rig, "Main", plate).Single(c => c.Network == main);

            rig.Control.PlaceCandidate(row, new AddRequest(new DrawingPoint(0, 0), AddScope.All, plate));

            NetworkNode placed = rig.Graph.Nodes.OfType<NetworkNode>().Last();
            NodeLink link = Assert.Single(rig.Graph.NodeLinks, l => l.SupplierNode == placed);
            Assert.Equal(consumer.ViewModel.Id.Value, link.ConsumerNode.NodeID);
        }

        [AvaloniaFact]
        public void QuickAdd_ARefusedPairIsSkippedNotThrown() {
            using NetworkRig rig = RigWithNetworks(out Network main, out _);
            NetworkNodeElement loader = rig.Node(main, new DrawingPoint(-300, 0));
            rig.Supply(loader, "iron-plate", new DrawingPoint(-300, 300));
            NetworkNodeElement puller = rig.Node(main, new DrawingPoint(300, 0));
            rig.Layout();
            var link = new AddLinkContext(rig.Pair("iron-plate"), NewNodeType.Consumer, new FRange(0, 0, true), puller, NodeDirection.Up);
            var row = new AddCandidate(AddKind.Network, null, null, null, main.Name, "Train network", main);
            int before = rig.Graph.NodeLinks.Count();

            rig.Control.PlaceCandidate(row, new AddRequest(new DrawingPoint(300, -300), AddScope.All, link));

            Assert.Equal(3, rig.Graph.Nodes.OfType<NetworkNode>().Count());
            Assert.Equal(before, rig.Graph.NodeLinks.Count());
        }

        [AvaloniaFact]
        public void QuickAdd_TheSiloRowPlacesASiloWithTheDraggedItemAsCargo() {
            using NetworkRig rig = NetworkRig.CreateWithRocketLift();
            (AddLinkContext plate, _) = DragFrom(rig, Launchable(rig), outputSide: true);
            AddCandidate row = Search(rig, "rocket silo", plate).Single(c => c.Kind == AddKind.RocketSilo);

            rig.Control.PlaceCandidate(row, new AddRequest(new DrawingPoint(0, 0), AddScope.All, plate));

            RocketSiloNode silo = Assert.Single(rig.Graph.Nodes.OfType<RocketSiloNode>());
            Assert.True(silo.HasCargo);
            Assert.Contains(plate.Item, silo.CargoItems);
            Assert.Single(rig.Graph.NodeLinks);
        }

        [AvaloniaFact]
        public void VoiceOver_QuickAddAndPopover_QuickAddRows() {
            using NetworkRig rig = RigWithNetworks(out Network main, out _);
            _ = Nodes(rig, main, 4).ToList();
            string cargo = Launchable(rig);
            (AddLinkContext plate, _) = DragFrom(rig, cargo, outputSide: true);

            var palette = OpenPalette(rig, "", AddScope.All, plate);
            var vm = (QuickAddViewModel)palette.DataContext!;
            vm.Query = "Main";
            Dispatcher.UIThread.RunJobs();
            Assert.StartsWith("Main, train network, 4 nodes", AutomationProperties.GetName(Rows(palette).Single(r => r.Label == "Main")));

            vm.Query = "New Train";
            Dispatcher.UIThread.RunJobs();
            Assert.StartsWith("New Train Network", AutomationProperties.GetName(Rows(palette).Single(r => r.Label == "New Train Network")));
            Assert.DoesNotContain("train network,", AutomationProperties.GetName(Rows(palette).Single(r => r.Label == "New Train Network")));

            vm.Query = "Rocket silo";
            Dispatcher.UIThread.RunJobs();
            int perRocket = RocketLift / (int)rig.Cache.Items[cargo].Weight;
            Assert.StartsWith($"Rocket silo, cargo, {perRocket} per rocket", AutomationProperties.GetName(Rows(palette).Single(r => r.Label == "Rocket silo")));
        }
    }
}
