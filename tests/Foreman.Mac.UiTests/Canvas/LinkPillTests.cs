using Avalonia.Headless.XUnit;
using Foreman.Graph;
using Foreman.Mac.Canvas;
using Foreman.Mac.Canvas.Elements;
using Foreman.Mac.Canvas.KitSkia;
using Foreman.Mac.Kit.Appearance;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.UiTests.Views;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.Mac.Views.Networks;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace Foreman.Mac.UiTests.Canvas {
    public class LinkPillTests {
        private static readonly Point Bottom = new(0, 200), Top = new(0, -200);
        private static readonly float[] SlideSteps = [8f, 16f, 24f];

        private static SKPoint MidPoint(IReadOnlyList<SKPoint> line, float fraction = 0.5f) {
            float total = 0;
            for (int i = 1; i < line.Count; i++)
                total += LinkRouter.Distance(line[i - 1], line[i]);
            float target = total * fraction;
            for (int i = 1; i < line.Count; i++) {
                float segment = LinkRouter.Distance(line[i - 1], line[i]);
                if (segment >= target && segment > 0)
                    return new SKPoint(line[i - 1].X + ((line[i].X - line[i - 1].X) * target / segment), line[i - 1].Y + ((line[i].Y - line[i - 1].Y) * target / segment));
                target -= segment;
            }
            return line[^1];
        }

        private static float PathLength(IReadOnlyList<SKPoint> line) {
            float total = 0;
            for (int i = 1; i < line.Count; i++)
                total += LinkRouter.Distance(line[i - 1], line[i]);
            return total;
        }

        private static void Layout(LogisticsRig rig) {
            using SKSurface surface = rig.Paint();
        }

        [AvaloniaTheory]
        [InlineData(3, "½ belt")]
        [InlineData(15, "1 belt")]
        [InlineData(20, "1½ belts")]
        [InlineData(30, "2 belts")]
        [InlineData(35, "2½ belts")]
        public void Text_ReadsTheLaneCount(double rate, string expected) {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", Bottom, Top, rate);
            Layout(rig);

            Assert.Equal(expected, link.Pill.Text);
            Assert.True(link.Pill.IsVisible);
            Assert.False(link.Pill.IsFixed);
        }

        [AvaloniaFact]
        public void Text_PumpsFixedAndUnsolved() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement fluid = rig.Link("water", new Point(-300, 200), new Point(-300, -200), 1800);
            rig.Domain(fluid).Transport = TransportKind.Pumped;
            LinkElement fixedLink = rig.Link("iron-plate", Bottom, Top, 3);
            rig.Domain(fixedLink).FixedLanes = 2;
            rig.Recompute();
            Layout(rig);

            Assert.Equal("2 pumps", fluid.Pill.Text);
            Assert.Equal("Fixed 1 belt", fixedLink.Pill.Text);
            Assert.True(fixedLink.Pill.IsFixed);

            LinkElement unsolved = rig.Link("copper-plate", new Point(300, 200), new Point(300, -200), 3);
            rig.Domain(unsolved).SupplierNode.SolveState = NodeSolveState.NeverSolved;
            rig.Recompute();
            Layout(rig);

            Assert.Equal("—", unsolved.Pill.Text);
        }

        [AvaloniaFact]
        public void Anatomy_IsSixteenTallCentredOnTheMidpointWithAHitMargin() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", Bottom, Top, 3);
            Layout(rig);
            CanvasTokens tokens = TokenBridge.Current;
            LinkPill pill = link.Pill;

            Assert.Equal(16f, pill.Bounds.Height);
            Assert.Equal(MathF.Ceiling(3 + 12 + 4 + NodeCardPainter.Measure("½ belt", 10, tokens.CanvasEmphasizedWeight) + 6), pill.Bounds.Width);
            SKPoint mid = MidPoint(link.Polyline);
            Assert.InRange(pill.Bounds.MidX, mid.X - 1, mid.X + 1);
            Assert.InRange(pill.Bounds.MidY, mid.Y - 1, mid.Y + 1);
            Assert.Equal(SKRect.Inflate(pill.Bounds, 2, 2), pill.HitBounds);
        }

        [AvaloniaFact]
        public void Anatomy_FillAndBorderFollowTheTokens() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", Bottom, Top, 3);
            Layout(rig);
            CanvasTokens tokens = TokenBridge.Current;
            SKRect bounds = link.Pill.Bounds;

            using SKSurface surface = rig.Paint();

            PixelColors.AssertClose(tokens.WellBackground, rig.Pixel(surface, bounds.Right - 4, bounds.MidY));
            PixelColors.AssertClose(PixelColors.Over(tokens.NodeTabBorder, tokens.WellBackground), rig.Pixel(surface, bounds.MidX, bounds.Top));
        }

        [AvaloniaFact]
        public void Anatomy_HoverSelectedAndFocusRestyleThePill() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", Bottom, Top, 3);
            Layout(rig);
            CanvasTokens tokens = TokenBridge.Current;
            SKRect bounds = link.Pill.Bounds;

            link.IsHovered = true;
            using (SKSurface hovered = rig.Paint())
                PixelColors.AssertClose(PixelColors.Over(tokens.ControlBackgroundHover, tokens.WellBackground), rig.Pixel(hovered, bounds.Right - 4, bounds.MidY));
            link.IsHovered = false;

            link.IsSelected = true;
            using (SKSurface selected = rig.Paint())
                PixelColors.AssertClose(PixelColors.Over(tokens.NodeSelected, tokens.WellBackground), rig.Pixel(selected, bounds.MidX, bounds.Top));

            link.IsFocused = true;
            using (SKSurface focused = rig.Paint())
                PixelColors.AssertClose(PixelColors.Over(tokens.FocusRing, rig.Viewer.BackgroundColor), rig.Pixel(focused, bounds.MidX, bounds.Top - 4));
        }

        [AvaloniaFact]
        public void Anatomy_OrthogonalCentresOnAStraightRunInTheMiddleFortyPercent() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", new Point(-200, 200), new Point(200, -200), 3, LinkRouting.Orthogonal);
            Layout(rig);

            IReadOnlyList<SKPoint> line = link.Polyline;
            SKPoint centre = new(link.Pill.Bounds.MidX, link.Pill.Bounds.MidY);
            float along = LinkRouter.AlongLength(line, centre);
            float total = PathLength(line);

            Assert.InRange(along, total * 0.3f - 1, total * 0.7f + 1);
            Assert.True(LinkRouter.DistanceToPolyline(line, centre) <= 1);
            Assert.Contains(link.PathSegments(), s => s.ArcRadius == 0 && LinkRouter.DistanceToPolyline([s.From, s.To], centre) <= 1);
        }

        [AvaloniaFact]
        public void ZeroRate_HasNoPill() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", Bottom, Top, 0);
            Layout(rig);

            Assert.Null(link.Pill.Text);
            Assert.False(link.Pill.IsVisible);
        }

        [AvaloniaFact]
        public void Sharing_BothPartnersShowTheGlyphAndTheHaloFollowsHover() {
            using LogisticsRig rig = LogisticsRig.Create();
            NodeId recipe = rig.Viewer.Session.Editor.CreateRecipeNode(new RecipeQualityPair(rig.Cache.Recipes["electronic-circuit"], rig.Cache.DefaultQuality!), new Point(0, -200));
            NodeId iron = rig.Viewer.Session.Editor.CreateSupplierNode(rig.Pair("iron-plate"), new Point(-150, 200));
            NodeId cable = rig.Viewer.Session.Editor.CreateSupplierNode(rig.Pair("copper-cable"), new Point(150, 200));
            LinkElement ironLink = rig.LinkBetween(iron, recipe, rig.Pair("iron-plate"), 3);
            LinkElement cableLink = rig.LinkBetween(cable, recipe, rig.Pair("copper-cable"), 5);
            Layout(rig);

            Assert.True(ironLink.Pill.ShowsShareGlyph);
            Assert.True(cableLink.Pill.ShowsShareGlyph);
            Assert.False(ironLink.IsPartnerHaloShown);

            rig.Viewer.SetHoveredLink(ironLink);

            Assert.True(cableLink.IsPartnerHaloShown);
            Assert.False(ironLink.IsPartnerHaloShown);
            string tooltip = string.Join("\n", ironLink.GetToolTips(new Point(0, 0)).Select(t => t.Text));
            Assert.Equal("Iron plate: ½ belt, shared with Copper cable\nTransport belt · 3/s of 7.5/s a lane", tooltip);
        }

        [AvaloniaFact]
        public void Visibility_NeedsRegularZoomDetailLengthAndTheLayer() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", Bottom, Top, 3);
            Layout(rig);
            Assert.True(link.Pill.IsVisible);

            rig.Control.Viewport.ViewScale = 0.49f;
            Layout(rig);
            Assert.False(link.Pill.IsVisible);

            rig.Control.Viewport.ViewScale = 0.5f;
            Layout(rig);
            Assert.True(link.Pill.IsVisible);

            rig.Viewer.Context.LevelOfDetail = LevelOfDetail.Low;
            Layout(rig);
            Assert.False(link.Pill.IsVisible);
            rig.Viewer.Context.LevelOfDetail = LevelOfDetail.Medium;

            rig.Viewer.Context.ShowLogistics = false;
            Layout(rig);
            Assert.False(link.Pill.IsVisible);
            rig.Viewer.Context.ShowLogistics = true;

            ItemQualityPair copper = rig.Pair("copper-plate");
            NodeId near = rig.Viewer.Session.Editor.CreateSupplierNode(copper, new Point(300, 200));
            NodeId far = rig.Viewer.Session.Editor.CreateConsumerNode(copper, new Point(300, 0));
            BaseNodeElement nearElement = rig.Viewer.NodeElementDictionary[near], farElement = rig.Viewer.NodeElementDictionary[far];
            nearElement.PrePaint();
            farElement.PrePaint();
            rig.Viewer.Session.Editor.SetLocation(far, new Point(300, 200 - (nearElement.Height / 2) - (farElement.Height / 2) - 60));
            LinkElement shortLink = rig.LinkBetween(near, far, copper, 3);
            Layout(rig);
            Assert.True(PathLength(shortLink.Polyline) < shortLink.Pill.Bounds.Width + 24, $"path {PathLength(shortLink.Polyline)}");
            Assert.False(shortLink.Pill.IsVisible);
        }

        [AvaloniaFact]
        public void Visibility_OverlappingPillOfTheHigherLinkIdSlidesAlongItsPath() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement first = rig.Link("iron-plate", Bottom, Top, 3);
            LinkElement second = rig.Link("iron-plate", Bottom, Top, 3);
            Layout(rig);

            Assert.True(first.Pill.IsVisible);
            Assert.True(second.Pill.IsVisible);
            Assert.False(SKRect.Intersect(first.Pill.Bounds, second.Pill.Bounds) is { Width: > 0, Height: > 0 });
            Assert.Equal(0, first.Pill.Slide);
            Assert.Contains(Math.Abs(second.Pill.Slide), SlideSteps);
        }

        [AvaloniaFact]
        public void Visibility_HiddenPillKeepsItsTooltip() {
            using LogisticsRig rig = LogisticsRig.Create();
            List<LinkElement> links = [.. Enumerable.Range(0, 8).Select(_ => rig.Link("iron-plate", Bottom, Top, 3))];
            Layout(rig);

            LinkElement hidden = links.First(l => !l.Pill.IsVisible);
            SKPoint at = MidPoint(hidden.Polyline, 0.5f);

            Assert.Equal("Iron plate: ½ belt\nTransport belt · 3/s of 7.5/s a lane", hidden.GetToolTips(new Point((int)at.X, (int)at.Y)).Single().Text);
        }

        [AvaloniaFact]
        public void Border_SwitchesToTheContrastValueUnderIncreaseContrast() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", Bottom, Top, 3);
            AppearanceHub? previous = AppearanceHub.Current;
            AppearanceHub? hub = null;
            try {
                hub = new AppearanceHub((Foreman.Mac.App)Avalonia.Application.Current!, new TokenBridgeTests.HighContrastAppearance());
                AppearanceHub.Current = hub;
                hub.Refresh();
                TokenBridge.Refresh();
                Layout(rig);
                using SKSurface surface = rig.Paint();
                SKRect bounds = link.Pill.Bounds;

                Assert.True(TokenBridge.Current.IncreaseContrast);
                PixelColors.AssertClose(PixelColors.Over(TokenBridge.ColorIn("Foreman.Color.NodeTabBorderContrast", Avalonia.Application.Current!.ActualThemeVariant), TokenBridge.Current.WellBackground), rig.Pixel(surface, bounds.MidX, bounds.Top));
            } finally {
                hub?.Dispose();
                AppearanceHub.Current = previous;
                TokenBridge.Refresh();
            }
        }

        [Fact]
        public void Visibility_SlidesInStepsOfEightUpToTwentyFourThenHides() {
            SKPoint[] flat = [new(0, 0), new(600, 0)];
            SKSize size = new(60, 16);
            PillPlacement[] slides = LinkPill.Resolve([new PillSlot(flat, 150, size), new PillSlot(flat, 190, size)]);

            Assert.True(slides[0].Visible);
            Assert.Equal(0, slides[0].Slide);
            Assert.True(slides[1].Visible);
            Assert.Equal(24, slides[1].Slide);

            PillPlacement[] hidden = LinkPill.Resolve([new PillSlot(flat, 150, size), new PillSlot(flat, 150, size)]);
            Assert.True(hidden[0].Visible);
            Assert.False(hidden[1].Visible);
        }

        [AvaloniaFact]
        public void OverConstrained_KeepsItsStrokeAndPillWithTheLayerOff() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", Bottom, Top, 60);
            NodeLink domain = rig.Domain(link);
            domain.Belt = rig.Cache.Belts["fast-transport-belt"];
            domain.FixedLanes = 2;
            domain.OverrunPerSec = 30;
            rig.Recompute();
            rig.Viewer.Context.ShowLogistics = false;
            Layout(rig);
            CanvasTokens tokens = TokenBridge.Current;

            Assert.True(link.Pill.IsOver);
            Assert.True(link.Pill.IsVisible);
            Assert.Equal("Over by 1 belt", link.Pill.Text);
            Assert.Equal("Two lanes carry 30/s, but this link needs 60/s.", link.GetToolTips(new Point(0, 0)).Single().Text);

            using SKSurface surface = rig.Paint();
            SKRect bounds = link.Pill.Bounds;
            PixelColors.AssertClose(tokens.Error, rig.Pixel(surface, bounds.MidX, bounds.Top));
            Assert.Contains(Enumerable.Range(0, 24).Select(step => rig.Pixel(surface, bounds.Right - 6 - step, bounds.MidY)), c => Math.Abs(c.Red - tokens.Error.Red) + Math.Abs(c.Green - tokens.Error.Green) + Math.Abs(c.Blue - tokens.Error.Blue) < 120);
            SKPoint start = MidPoint(link.Polyline, 0.3f);
            List<SKColor> strip = [.. Enumerable.Range(0, 28).Select(step => rig.Pixel(surface, start.X, start.Y - step))];
            Assert.Contains(strip, c => c.Red == tokens.Error.Red && c.Green == tokens.Error.Green && c.Blue == tokens.Error.Blue);
            Assert.Contains(strip, c => c.Red != tokens.Error.Red || c.Green != tokens.Error.Green || c.Blue != tokens.Error.Blue);
        }

        [AvaloniaFact]
        public void OverConstrained_ShortOfHalfABeltReadsHalfABelt() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", Bottom, Top, 15);
            NodeLink domain = rig.Domain(link);
            domain.FixedLanes = 1;
            domain.OverrunPerSec = 7.5;
            rig.Recompute();
            Layout(rig);

            Assert.Equal("Over by ½ belt", link.Pill.Text);
        }

        [AvaloniaFact]
        public void OverConstrained_BelowHalfZoomLeavesATenPointErrorDot() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", Bottom, Top, 60);
            NodeLink domain = rig.Domain(link);
            domain.FixedLanes = 1;
            domain.OverrunPerSec = 52.5;
            rig.Recompute();
            rig.Control.Viewport.ViewScale = 0.4f;
            Layout(rig);

            Assert.False(link.Pill.IsVisible);
            Assert.True(link.Pill.IsDot);
            Assert.Equal(10f, link.Pill.Bounds.Width);
            Assert.Equal(10f, link.Pill.Bounds.Height);

            using SKSurface surface = rig.Paint();
            PixelColors.AssertClose(TokenBridge.Current.Error, rig.Pixel(surface, link.Pill.Bounds.MidX, link.Pill.Bounds.MidY));
        }

        [AvaloniaFact]
        public void Pipeline_ShowsNothingUntilItPassesTheLimit() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("water", Bottom, Top, 1000);
            Layout(rig);
            Assert.Null(link.Pill.Text);
            Assert.False(link.Pill.IsVisible);

            rig.Rate(link, 6200);
            Layout(rig);

            Assert.True(link.Pill.IsBadge);
            Assert.True(link.Pill.IsVisible);
            Assert.Equal("Pipe limit", link.Pill.Text);
            using SKSurface surface = rig.Paint();
            PixelColors.AssertClose(TokenBridge.Current.Warning, rig.Pixel(surface, link.Pill.Bounds.Right - 4, link.Pill.Bounds.MidY));
        }

        [AvaloniaTheory]
        [InlineData(TransportKind.Train, "Kit.Glyph.Train")]
        [InlineData(TransportKind.Bots, "Kit.Glyph.Bots")]
        public void TrainAndBots_DrawASixteenSquareMarkWithoutText(TransportKind kind, string glyph) {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", Bottom, Top, 3);
            rig.Domain(link).Transport = kind;
            rig.Recompute();
            Layout(rig);

            Assert.True(link.Pill.IsMark);
            Assert.True(link.Pill.IsVisible);
            Assert.Null(link.Pill.Text);
            Assert.Equal(glyph, link.Pill.IconKey);
            Assert.Equal(16f, link.Pill.Bounds.Width);
            Assert.Equal(16f, link.Pill.Bounds.Height);
        }

        [AvaloniaFact]
        public void Stale_AFailedSolveMarksTheCountOutOfDate() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", Bottom, Top, 3);
            Layout(rig);
            Assert.False(link.Pill.IsStale);

            rig.Domain(link).SupplierNode.SolveState = NodeSolveState.Stale;
            rig.Recompute();
            Layout(rig);

            Assert.True(link.Pill.IsStale);
            Assert.Equal("½ belt", link.Pill.Text);
        }

        [AvaloniaFact]
        public void Pointer_ClickSelectsTheLinkAndRightClickOpensTheLinkMenu() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", Bottom, Top, 3);
            Layout(rig);
            SKRect bounds = link.Pill.Bounds;
            var onPill = rig.Screen(bounds.Left + 2, bounds.Top - 1);

            Assert.Same(link, Assert.IsType<LinkElement>(rig.Control.HitTest(onPill)));
            rig.Fx.ClickAt(onPill);
            Assert.Same(link, Assert.Single(rig.Viewer.SelectedLinks));

            rig.Viewer.SelectLink(link, additive: false);
            rig.Viewer.ClearSelection();
            rig.Fx.RightClick(onPill);

            IReadOnlyList<MenuEntry> menu = rig.Control.LastContextMenuEntries!;
            Assert.Null(menu[^2].Caption);
            Assert.Equal("Show Inspector", menu[^1].Caption);
            Assert.Equal("Delete Link", menu[^3].Caption);
        }

        [AvaloniaFact]
        public void LinkMenu_ShowInspectorSelectsTheLinkAndAsksForTheInspector() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement link = rig.Link("iron-plate", Bottom, Top, 3);
            LinkElement? asked = null;
            rig.Control.LinkInspectorRequested += (_, requested) => asked = requested;

            rig.Control.BuildLinkMenu(link, new Point(0, 0)).Last().Invoke!();

            Assert.Same(link, asked);
            Assert.Same(link, Assert.Single(rig.Viewer.SelectedLinks));
        }

        private static (NetworkRig Rig, LinkElement Supply, LinkElement Pull) ShortRig(NetworkKind kind = NetworkKind.Train, bool trainData = true) {
            NetworkRig rig = trainData ? NetworkRig.CreateWithTrainData() : NetworkRig.Create();
            Network network = kind == NetworkKind.Train ? rig.Train("Main") : rig.Bots("Air");
            NetworkNodeElement loader = rig.Node(network, new Point(-300, 0));
            NetworkNodeElement puller = rig.Node(network, new Point(300, 0));
            LinkElement supply = rig.Supply(loader, "iron-plate", new Point(-300, 450), 6);
            LinkElement pull = rig.Pull(puller, "iron-plate", new Point(300, -450), 6);
            rig.WantManual(pull, 10);
            rig.Settle();
            rig.Layout();
            return (rig, supply, pull);
        }

        [AvaloniaTheory]
        [InlineData(NetworkKind.Train, "Kit.Glyph.Train")]
        [InlineData(NetworkKind.Bots, "Kit.Glyph.Bots")]
        public void Network_LinksKeepTheMarkWhenNothingIsShort(NetworkKind kind, string glyph) {
            (NetworkRig rig, LinkElement supply, _) = ShortRig(kind);
            using (rig) {
                Assert.True(supply.Pill.IsMark);
                Assert.False(supply.Pill.IsShort);
                Assert.Equal(glyph, supply.Pill.IconKey);
                Assert.Null(supply.Pill.Text);
                Assert.Equal(16f, supply.Pill.Bounds.Width);
            }
        }

        [AvaloniaFact]
        public void Network_ShortPullDrawsTheShortPillEvenWithTheLayerOff() {
            (NetworkRig rig, _, LinkElement pull) = ShortRig();
            using (rig) {
                rig.Control.SetShowLogistics(false);
                rig.Layout();
                CanvasTokens tokens = TokenBridge.Current;

                Assert.True(pull.Pill.IsShort);
                Assert.False(pull.Pill.IsMark);
                Assert.Equal("Short by 4/s", pull.Pill.Text);
                Assert.True(pull.Pill.IsVisible);
                Assert.Equal(16f, pull.Pill.Bounds.Height);
                Assert.Equal(MathF.Ceiling(3 + 10 + 4 + 10 + 4 + NodeCardPainter.Measure("Short by 4/s", 10, tokens.CanvasEmphasizedWeight) + 6), pull.Pill.Bounds.Width);

                SKRect bounds = pull.Pill.Bounds;
                using SKSurface surface = rig.Paint();
                PixelColors.AssertClose(tokens.Error, rig.Pixel(surface, bounds.MidX, bounds.Top));
                PixelColors.AssertClose(tokens.WellBackground, rig.Pixel(surface, bounds.Right - 3, bounds.MidY));
            }
        }

        [AvaloniaFact]
        public void Network_ShortPullIsAnErrorDotBelowHalfZoom() {
            (NetworkRig rig, _, LinkElement pull) = ShortRig();
            using (rig) {
                rig.Control.Viewport.ViewScale = 0.4f;
                rig.Layout();

                Assert.True(pull.Pill.IsDot);
                Assert.True(pull.Pill.IsShort);
                Assert.Equal(10f, pull.Pill.Bounds.Width);
                using SKSurface surface = rig.Paint();
                PixelColors.AssertClose(TokenBridge.Current.Error, rig.Pixel(surface, pull.Pill.Bounds.MidX, pull.Pill.Bounds.MidY));
            }
        }

        [AvaloniaFact]
        public void Network_TooltipsReadTheDesignerLines() {
            (NetworkRig rig, LinkElement supply, LinkElement pull) = ShortRig();
            using (rig) {
                NetworkLinkCount count = rig.Graph.NetworkCounts.For(rig.DomainLink(supply))!;
                string loads = NetworkText.LoadsNumber(count.LoadsPerMinute);
                Assert.Equal($"Iron plate by train, Main\n6/s · {loads} wagon loads/min", ToolTip(supply));
                Assert.Equal(
                    $"Iron plate by train, Main\n6/s · {NetworkText.LoadsNumber(rig.Graph.NetworkCounts.For(rig.DomainLink(pull))!.LoadsPerMinute)} wagon loads/min\n"
                    + "Main takes in 6/s of Iron plate, but its nodes pull 10/s. Feed more Iron plate into the network, or pull less.",
                    ToolTip(pull));
            }

            (NetworkRig bots, LinkElement botSupply, _) = ShortRig(NetworkKind.Bots, trainData: false);
            using (bots)
                Assert.Equal("Iron plate by bots, Air\n6/s", ToolTip(botSupply));
        }

        [AvaloniaFact]
        public void Network_OrdinaryTrainAndBotsLinksSayNothingIsCounted() {
            using LogisticsRig rig = LogisticsRig.Create();
            LinkElement train = rig.Link("iron-plate", new Point(-300, 200), new Point(-300, -200), 3);
            rig.Domain(train).Transport = TransportKind.Train;
            LinkElement bots = rig.Link("iron-plate", new Point(300, 200), new Point(300, -200), 3);
            rig.Domain(bots).Transport = TransportKind.Bots;
            rig.Recompute();
            Layout(rig);

            Assert.Equal("Iron plate by train\nNot on a network, so nothing is counted.", ToolTip(train));
            Assert.Equal("Iron plate by bots\nNot on a network, so nothing is counted.", ToolTip(bots));
        }

        private static string ToolTip(LinkElement link) => string.Join("\n", link.GetToolTips(new Point(0, 0)).Select(t => t.Text));

        [AvaloniaFact]
        public void Contrast_ErrorOnWellAndAccentTextOnTheFixedPillMeetFourAndAHalf() {
            foreach (Avalonia.Styling.ThemeVariant variant in new[] { Avalonia.Styling.ThemeVariant.Light, Avalonia.Styling.ThemeVariant.Dark }) {
                SKColor well = TokenBridge.ColorIn("Foreman.Color.WellBackground", variant);
                SKColor error = TokenBridge.ColorIn("Foreman.Color.Error", variant);
                SKColor fixedFill = PixelColors.Over(TokenBridge.ColorIn("Foreman.Color.AccentSoft", variant), well);
                SKColor accentText = TokenBridge.ColorIn("Foreman.Color.AccentText", variant);

                Assert.True(Ratio(error, well) >= 4.5, $"{variant} Error on WellBackground {Ratio(error, well):0.00}");
                Assert.True(Ratio(accentText, fixedFill) >= 4.5, $"{variant} AccentText on the Fixed pill {Ratio(accentText, fixedFill):0.00}");
            }
        }

        [Theory]
        [InlineData("Belt")]
        [InlineData("Pump")]
        [InlineData("Train")]
        [InlineData("Bots")]
        [InlineData("Share")]
        public void GlyphMasters_MatchTheKitTwentyGrid(string name) {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
            XDocument glyphs = XDocument.Load(System.IO.Path.Combine(root, "src", "Foreman.Mac.Kit", "Themes", "Glyphs.axaml"));
            XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
            string kit = glyphs.Descendants().Single(e => (string?)e.Attribute(x + "Key") == $"Kit.Glyph.{name}.20").Value;

            Assert.Equal(SKPath.ParseSvgPathData(kit).ToSvgPathData(), GlyphPaths.Get($"Kit.Glyph.{name}").ToSvgPathData());
        }

        private static double Ratio(SKColor a, SKColor b) =>
            ContrastAssert.ContrastRatio(Avalonia.Media.Color.FromArgb(a.Alpha, a.Red, a.Green, a.Blue), Avalonia.Media.Color.FromArgb(b.Alpha, b.Red, b.Green, b.Blue));
    }
}
