using Avalonia.Headless.XUnit;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Mac.Canvas;
using Foreman.Mac.Canvas.Elements;
using Foreman.Mac.Canvas.KitSkia;
using Foreman.Mac.UiTests.support;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Nodes;
using SkiaSharp;
using System.Drawing;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Foreman.Mac.UiTests.Canvas {
    public class InputTabSegmentTests {
        private sealed class Fixture : System.IDisposable {
            public required LogisticsRig Rig { get; init; }
            public required RecipeNodeElement Node { get; init; }
            public required NodeId Id { get; init; }

            public IProductionGraphEditor Editor => Rig.Viewer.Session.Editor;
            public RecipeNode Domain => Rig.RecipeDomain(Node);
            public ItemQualityPair Plate => Rig.Pair("iron-plate");
            public ItemTabElement Tab => Node.ItemTabs.Single(t => t.LinkType == LinkType.Input && t.Item == Plate);

            public static Fixture Create(string recipe, string assembler, string inserter = InserterNodes.FastInserter) {
                LogisticsRig rig = LogisticsRig.CreateWithInserters();
                RecipeNodeElement node = rig.Recipe(recipe, assembler, new Point(0, 0));
                var fixture = new Fixture { Rig = rig, Node = node, Id = node.ViewModel.Id };
                fixture.Editor.SetInputInserter(fixture.Id, fixture.Plate, inserter);
                return fixture;
            }

            public static Fixture Auto() => Create("pipe", "assembling-machine-3");

            public void Solve(double buildings = 8) {
                Rig.Solve(Node, buildings);
                Rig.Paint().Dispose();
            }

            public void Dispose() => Rig.Dispose();
        }

        [AvaloniaFact]
        public void InputTab_Segment() {
            using Fixture fx = Fixture.Auto();
            fx.Solve();
            ItemTabElement tab = fx.Tab;

            Assert.True(tab.ShowsInserterSegment);
            Assert.Equal("1", tab.InserterCountText);
            Assert.False(tab.IsInserterFixed);
            Assert.False(tab.IsInserterError);
            Assert.Equal(1, tab.InserterDivider.Width);
            Assert.Equal(14, tab.InserterDivider.Height);
            Assert.Equal(12, tab.InserterIconRect.Width);
            Assert.Equal(12, tab.InserterIconRect.Height);
            Assert.Equal(TokenBridge.Current.Text, tab.InserterText.Color);
            Assert.Equal(10, tab.InserterText.Size);
            Assert.Equal(600, tab.InserterText.Weight);
            Assert.True(tab.InserterIconRect.Left > tab.InserterDivider.Right);
            SKRect rect = tab.TabGeometry().Rect;
            Assert.InRange(rect.Right - (rect.MidX + tab.InserterText.Rect.Right), TokenBridge.Current.Space15, TokenBridge.Current.Space15 + 1);
        }

        [AvaloniaFact]
        public void InputTab_Segment_HoldsAcrossSolverNoise() {
            using Fixture fx = Fixture.Auto();
            fx.Solve(8.0000001);

            InputInserterCount count = fx.Rig.Graph.Logistics.For(fx.Domain, fx.Plate)!;
            Assert.Equal("1", fx.Tab.InserterCountText);
            Assert.Equal(1, count.PerMachine);
            Assert.Equal(8, count.Total);
        }

        [AvaloniaFact]
        public void InputTab_Segment_HoldsAcrossPerMachineNoise() {
            using LogisticsRig probe = LogisticsRig.CreateWithInserters();
            var assembler = (AssemblerPrototype)probe.Cache.Assemblers["assembling-machine-3"];
            IQuality quality = probe.Cache.DefaultQuality!;
            double saved = assembler.SpeedInternal[quality];
            assembler.SpeedInternal[quality] = saved * (1 + 1e-8);
            try {
                using Fixture fx = Fixture.Auto();
                fx.Solve();

                InputInserterCount count = fx.Rig.Graph.Logistics.For(fx.Domain, fx.Plate)!;
                Assert.True(count.RatePerMachine / count.InserterRate > 1);
                Assert.Equal(1, count.PerMachine);
                Assert.Equal("1", fx.Tab.InserterCountText);
                Assert.Equal(8, count.Total);
            } finally {
                assembler.SpeedInternal[quality] = saved;
            }
        }

        [AvaloniaFact]
        public void InputTab_Segment_GrowsTheTab() {
            using Fixture fx = Fixture.Auto();
            fx.Solve();
            int with = fx.Tab.Width;
            fx.Rig.Viewer.Context.ShowLogistics = false;
            fx.Rig.Paint().Dispose();

            Assert.False(fx.Tab.ShowsInserterSegment);
            Assert.True(with > fx.Tab.Width);
        }

        [AvaloniaFact]
        public void InputTab_Segment_OnlyItemInputsOfRecipeNodes() {
            using Fixture fx = Fixture.Auto();
            fx.Solve();
            Assert.All(fx.Node.ItemTabs.Where(t => t.LinkType == LinkType.Output), t => Assert.False(t.ShowsInserterSegment));

            using Fixture fluid = Fixture.Create("plastic-bar", "assembling-machine-3");
            fluid.Solve();
            ItemTabElement gas = fluid.Node.ItemTabs.Single(t => t.LinkType == LinkType.Input && t.Item.Item is IFluid);
            ItemTabElement coal = fluid.Node.ItemTabs.Single(t => t.LinkType == LinkType.Input && t.Item.Item is not IFluid);
            Assert.False(gas.ShowsInserterSegment);
            Assert.True(coal.ShowsInserterSegment);

            using LogisticsRig rig = LogisticsRig.CreateWithInserters();
            rig.Link("iron-plate", new Point(0, 200), new Point(0, -200), 3);
            rig.Paint().Dispose();
            Assert.All(rig.Viewer.NodeElementDictionary.Values.SelectMany(n => n.ItemTabs), t => Assert.False(t.ShowsInserterSegment));
        }

        [AvaloniaFact]
        public void InputTab_Segment_HidesForLayerDetailZoomAndNoInserter() {
            using Fixture fx = Fixture.Auto();
            fx.Solve();
            Assert.True(fx.Tab.ShowsInserterSegment);

            fx.Rig.Viewer.Context.ShowLogistics = false;
            fx.Rig.Paint().Dispose();
            Assert.False(fx.Tab.ShowsInserterSegment);
            fx.Rig.Viewer.Context.ShowLogistics = true;

            fx.Rig.Viewer.Context.LevelOfDetail = LevelOfDetail.Low;
            fx.Rig.Paint().Dispose();
            Assert.False(fx.Tab.ShowsInserterSegment);
            fx.Rig.Viewer.Context.LevelOfDetail = LevelOfDetail.Medium;

            fx.Rig.Control.Viewport.ViewScale = 0.49f;
            fx.Rig.Paint().Dispose();
            Assert.False(fx.Tab.ShowsInserterSegment);
            fx.Rig.Control.Viewport.ViewScale = 1f;
            fx.Rig.Paint().Dispose();
            Assert.True(fx.Tab.ShowsInserterSegment);

            DataCache cache = fx.Rig.Cache;
            PropertyInfo version = typeof(DataCache).GetProperty(nameof(DataCache.Version))!;
            object? oldVersion = version.GetValue(cache);
            try {
                version.SetValue(cache, 1);
                fx.Solve();
                Assert.False(fx.Tab.ShowsInserterSegment);
            } finally {
                version.SetValue(cache, oldVersion);
            }
            fx.Solve();
            Assert.True(fx.Tab.ShowsInserterSegment);

            fx.Rig.Graph.DefaultInserter = null;
            fx.Editor.SetInputInserter(fx.Id, fx.Plate, null);
            fx.Solve();
            Assert.False(fx.Tab.ShowsInserterSegment);
        }

        [AvaloniaFact]
        public void InputTab_Segment_FixedIsACapsule() {
            using Fixture fx = Fixture.Auto();
            fx.Editor.SetInputFixedInserters(fx.Id, fx.Plate, 1);
            fx.Solve();
            ItemTabElement tab = fx.Tab;

            Assert.True(tab.IsInserterFixed);
            Assert.Equal("1", tab.InserterCountText);
            Assert.Equal(SKRect.Empty, tab.InserterDivider);
            Assert.Equal(14, tab.InserterCapsule.Height);
            Assert.Equal(TokenBridge.Current.AccentText, tab.InserterText.Color);
            Assert.True(tab.InserterCapsule.Left <= tab.InserterIconRect.Left);
            SKRect rect = tab.TabGeometry().Rect;
            Assert.True(tab.InserterCapsule.Right >= rect.MidX + tab.InserterText.Rect.Right);
        }

        [AvaloniaFact]
        public void InputTab_Error_UnderFixedBuildings() {
            using Fixture fx = Fixture.Create("pipe-to-ground", "assembling-machine-2");
            RecipeNodeController controller = InserterNodes.Controller(fx.Editor, fx.Id);
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(8);
            fx.Editor.SetInputFixedInserters(fx.Id, fx.Plate, 2);
            RecipeNode domain = fx.Domain;
            domain.SetSolvedRate(8 / domain.FactoryRate());
            domain.SolveState = NodeSolveState.Current;
            fx.Rig.Recompute();
            fx.Rig.Paint().Dispose();
            ItemTabElement tab = fx.Tab;

            Assert.True(tab.IsInserterError);
            Assert.Equal(TokenBridge.Current.Error, tab.InserterText.Color);
            Assert.Equal(TokenBridge.Current.Error, tab.RateText.Color);
            Assert.True(fx.Node.FlowUndersupplied);
            Assert.Equal(TokenBridge.Current.Error, tab.TabGeometry().Stroke);
            Assert.True(domain.IsInserterShort);
            Assert.EndsWith(", short", tab.AutomationName);
        }

        [AvaloniaFact]
        public void InputTab_Tooltip() {
            using Fixture fx = Fixture.Auto();
            fx.Solve();
            Assert.Equal("Iron plate: 20/s in\n1 per machine, 8 in total (Fast inserter)", fx.Tab.GetToolTips(new Point(0, 0))[0].Text);

            using Fixture limited = Fixture.Create("pipe-to-ground", "assembling-machine-2");
            limited.Editor.SetInputFixedInserters(limited.Id, limited.Plate, 2);
            limited.Solve();
            Assert.Equal(
                "Iron plate: 60/s in\n2 per machine, 24 in total (Fast inserter)\nFixed.\nInserter-limited: the node needs 12 buildings instead of 8.",
                limited.Tab.GetToolTips(new Point(0, 0))[0].Text);
        }

        [AvaloniaFact]
        public void VoiceOver_InputTab() {
            using Fixture fx = Fixture.Auto();
            fx.Solve();
            Assert.Equal("Iron plate, 20/s in, 1 per machine, 8 in total, Fast inserter", fx.Tab.AutomationName);

            fx.Editor.SetInputFixedInserters(fx.Id, fx.Plate, 1);
            fx.Solve();
            Assert.Equal("Iron plate, 20/s in, 1 per machine, 8 in total, Fast inserter, fixed", fx.Tab.AutomationName);
        }
    }
}
