using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Mac.Canvas;
using Foreman.Mac.Canvas.Elements;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Nodes;
using SkiaSharp;
using System;
using System.Drawing;
using AvaloniaPoint = Avalonia.Point;

namespace Foreman.Mac.UiTests.support {
    internal sealed class LogisticsRig : IDisposable {
        public const int Width = 900, Height = 700;

        public required CanvasFixture Fx { get; init; }

        public GraphViewer Viewer => Fx.Viewer;
        public GraphCanvasControl Control => Fx.Control;
        public DataCache Cache => Fx.Cache;
        public ProductionGraph Graph => Viewer.Graph;

        public static LogisticsRig Create() {
            CanvasFixture fx = CanvasFixture.WithVanilla();
            fx.Viewer.Graph.SeedLogisticsDefaults(fx.Cache, "transport-belt", null, "pump", TransportKind.Pipeline);
            return new LogisticsRig { Fx = fx };
        }

        public static LogisticsRig CreateWithInserters() {
            CanvasFixture fx = CanvasFixture.WithVanilla();
            fx.Viewer.Graph.SeedLogisticsDefaults(fx.Cache, "transport-belt", "inserter", "pump", TransportKind.Pipeline);
            return new LogisticsRig { Fx = fx };
        }

        public RecipeNodeElement Recipe(string recipe, string assembler, Point at) =>
            (RecipeNodeElement)Viewer.NodeElementDictionary[InserterNodes.Create(Viewer.Session.Editor, Cache, recipe, assembler, at)];

        public RecipeNode RecipeDomain(RecipeNodeElement element) => InserterNodes.Domain(Viewer.Session, element.ViewModel.Id);

        public void Solve(RecipeNodeElement element, double buildings) => InserterNodes.Solve(Graph, RecipeDomain(element), buildings);

        public ItemQualityPair Pair(string item) => new(Cache.Items[item], Cache.DefaultQuality!);

        public LinkElement Link(string item, Point supplierAt, Point consumerAt, double ratePerSec = 3, LinkRouting routing = LinkRouting.Rounded) {
            ItemQualityPair pair = Pair(item);
            NodeId supplier = Viewer.Session.Editor.CreateSupplierNode(pair, supplierAt);
            NodeId consumer = Viewer.Session.Editor.CreateConsumerNode(pair, consumerAt);
            return LinkBetween(supplier, consumer, pair, ratePerSec, routing);
        }

        public LinkElement LinkBetween(NodeId supplier, NodeId consumer, ItemQualityPair pair, double ratePerSec, LinkRouting routing = LinkRouting.Rounded) {
            LinkId id = Viewer.Session.Editor.CreateLink(supplier, consumer, pair, routing);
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
        }

        public void Recompute() => Graph.RecomputeLogistics();

        public LinkCount Count(LinkElement link) => Graph.Logistics.For(Domain(link))!;

        public SKSurface Paint() {
            SKSurface surface = SKSurface.Create(new SKImageInfo(Width, Height));
            Viewer.Paint(surface.Canvas);
            return surface;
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
