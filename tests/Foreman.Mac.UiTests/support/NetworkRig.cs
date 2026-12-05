using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Mac.Canvas;
using Foreman.Mac.Canvas.Elements;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using SkiaSharp;
using System;
using System.Linq;
using System.Drawing;
using AvaloniaPoint = Avalonia.Point;

namespace Foreman.Mac.UiTests.support {
    internal sealed class NetworkRig : IDisposable {
        public const int Width = 900, Height = 700;

        public required CanvasFixture Fx { get; init; }

        public GraphViewer Viewer => Fx.Viewer;
        public GraphCanvasControl Control => Fx.Control;
        public DataCache Cache => Fx.Cache;
        public ProductionGraph Graph => Viewer.Graph;

        public static NetworkRig Create(bool sheetHost = false) {
            CanvasFixture fx = CanvasFixture.WithVanilla(sheetHost);
            fx.Viewer.Graph.SeedLogisticsDefaults(fx.Cache, "transport-belt", null, "pump", TransportKind.Pipeline);
            return new NetworkRig { Fx = fx };
        }

        public static NetworkRig CreateWithTrainData() {
            NetworkRig rig = Create();
            rig.Graph.NetworkFigures = new NetworkFigures(
                new CargoWagonPrototype(new DataCache(false), "cargo-wagon", "cargo-wagon", 40),
                new FluidWagonPrototype(new DataCache(false), "fluid-wagon", "fluid-wagon", 50000), null, null, null, true);
            return rig;
        }

        public static NetworkRig CreateWithRocketLift() {
            NetworkRig rig = Create(sheetHost: true);
            rig.Graph.NetworkFigures = new NetworkFigures(null, null, null, null, 1_000_000d, true);
            return rig;
        }

        public RocketSiloNodeElement Silo(Point at) {
            IRocketSilo silo = Cache.RocketSilos.Values.First();
            NodeId id = Viewer.Session.Editor.CreateRocketSiloNode(new RecipeQualityPair(Cache.Recipes[silo.FixedRecipe!], Cache.DefaultQuality!), at);
            return (RocketSiloNodeElement)Viewer.NodeElementDictionary[id];
        }

        public RocketSiloNode SiloDomain(RocketSiloNodeElement element) {
            Viewer.Session.TryGetDomainNode(element.ViewModel.Id, out BaseNode? node);
            return (RocketSiloNode)node!;
        }

        public ItemQualityPair CargoItem(RocketSiloNodeElement silo, int index) {
            RocketSiloNode domain = SiloDomain(silo);
            return Cache.Items.Values.OrderBy(i => i.Name).Select(i => new ItemQualityPair(i, Cache.DefaultQuality!))
                .Where(pair => !domain.Inputs.Contains(pair) && domain.CanTakeInput(pair)).ElementAt(index);
        }

        public LinkElement Load(RocketSiloNodeElement silo, ItemQualityPair item, Point supplierAt, double ratePerSec) {
            NodeId supplier = Viewer.Session.Editor.CreateSupplierNode(item, supplierAt);
            return Connect(supplier, silo.ViewModel.Id, item, ratePerSec);
        }

        public Network Train(string? name = null) => Graph.CreateNetwork(NetworkKind.Train, name);

        public Network Bots(string? name = null) => Graph.CreateNetwork(NetworkKind.Bots, name);

        public NetworkNodeElement Node(Network network, Point at) =>
            (NetworkNodeElement)Viewer.NodeElementDictionary[Viewer.Session.Editor.CreateNetworkNode(network.Id, at)];

        public NetworkNode Domain(NetworkNodeElement element) {
            Viewer.Session.TryGetDomainNode(element.ViewModel.Id, out BaseNode? node);
            return (NetworkNode)node!;
        }

        public ItemQualityPair Pair(string item) => new(Cache.Items[item], Cache.DefaultQuality!);

        public LinkElement Supply(NetworkNodeElement node, string item, Point supplierAt, double ratePerSec = 3) {
            ItemQualityPair pair = Pair(item);
            NodeId supplier = Viewer.Session.Editor.CreateSupplierNode(pair, supplierAt);
            return Connect(supplier, node.ViewModel.Id, pair, ratePerSec);
        }

        public LinkElement Pull(NetworkNodeElement node, string item, Point consumerAt, double ratePerSec = 3) {
            ItemQualityPair pair = Pair(item);
            NodeId consumer = Viewer.Session.Editor.CreateConsumerNode(pair, consumerAt);
            return Connect(node.ViewModel.Id, consumer, pair, ratePerSec);
        }

        public LinkElement Connect(NodeId supplier, NodeId consumer, ItemQualityPair pair, double ratePerSec) {
            LinkId id = Viewer.Session.Editor.CreateLink(supplier, consumer, pair);
            LinkElement link = Viewer.LinkElementDictionary[id];
            Rate(link, ratePerSec);
            return link;
        }

        public NodeLink DomainLink(LinkElement link) {
            Viewer.Session.TryGetDomainLink(link.ViewModel.Id, out NodeLink? domain);
            return domain!;
        }

        public void WantManual(LinkElement pullLink, double wantedPerSec) {
            BaseNodeController controller = Viewer.Session.Editor.RequestNodeController(pullLink.ViewModel.ConsumerId)!;
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(wantedPerSec);
        }

        public void Rate(LinkElement link, double ratePerSec) {
            DomainLink(link).ThroughputPerSec = ratePerSec;
            Settle();
        }

        public void Settle() {
            foreach (BaseNode node in Graph.Nodes)
                node.SolveState = NodeSolveState.Current;
            Graph.RecomputeLogistics();
        }

        public void Recompute() => Graph.RecomputeLogistics();

        public SKSurface Paint() {
            SKSurface surface = SKSurface.Create(new SKImageInfo(Width, Height));
            Viewer.Paint(surface.Canvas);
            return surface;
        }

        public void Layout() {
            using SKSurface surface = Paint();
        }

        public AvaloniaPoint Screen(float graphX, float graphY) => Control.Viewport.GraphToScreen(new Point((int)MathF.Round(graphX), (int)MathF.Round(graphY)));

        public SKColor Pixel(SKSurface surface, float graphX, float graphY) {
            AvaloniaPoint screen = Control.Viewport.GraphToScreen(new Point((int)Math.Floor(graphX), (int)Math.Floor(graphY)));
            using SKImage image = surface.Snapshot();
            using SKPixmap pixmap = image.PeekPixels();
            return pixmap.GetPixelColor((int)screen.X, (int)screen.Y);
        }

        public void Dispose() => Fx.Dispose();
    }
}
