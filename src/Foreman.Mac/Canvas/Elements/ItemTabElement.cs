using Foreman;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Mac.Canvas;
using Foreman.Mac.Canvas.KitSkia;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Nodes;
using Foreman.Mac.Views.Logistics;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Foreman.Mac.Canvas.Elements {
    public enum TabVariant { Item, Pull, LaunchCap }

    //Ports ProductionGraphView/Elements/ItemTabElement.cs: draw/tooltip path plus the right-click delete-
    //connection menu (reference §4d).
    public sealed class ItemTabElement : GraphElement {
        private enum TabStroke { Regular, Overproduced, Short }

        public LinkType LinkType { get; }
        public TabVariant Variant { get; }
        public ItemQualityPair Item { get; }
        public IEnumerable<INodeLinkViewModel> Links =>
            LinkType == LinkType.Input ? nodeViewModel.InputLinks.Where(l => l.Item == Item) : nodeViewModel.OutputLinks.Where(l => l.Item == Item);

        public bool HideItemTab { get; set; }
        internal float Opacity { get; set; } = 1;
        internal bool IsPull => Variant == TabVariant.Pull;
        internal bool IsLaunchCap => Variant == TabVariant.LaunchCap;
        internal int? CargoPerRocket => LinkType == LinkType.Input && node is RocketSiloNodeElement silo ? silo.PerRocket(Item) : null;
        private bool preview;

        internal bool Preview {
            get => preview;
            set {
                preview = value;
                Layout();
            }
        }

        private readonly NodeElementContext context;
        private readonly BaseNodeElement node;
        private readonly INodeViewModel nodeViewModel;
        private readonly LabelFade rate = new();

        private TabStroke stroke;
        private NodeText rateText;
        private bool showsRate = true;
        private double rateValue;
        private InputInserterCount? inserterCount;
        private bool showsInserter, showsCargo;
        private NodeText inserterText;
        private SKColor cargoGlyphColor;
        private SKRect dividerRect, capsuleRect, inserterIconRect;

        public ItemTabElement(ItemQualityPair item, LinkType type, NodeElementContext context, BaseNodeElement node, TabVariant variant = TabVariant.Item) : base(node) {
            this.context = context;
            this.node = node;
            nodeViewModel = node.ViewModel;
            Item = item;
            LinkType = type;
            Variant = variant;
            Layout();
            X = 0;
            Y = 0;
        }

        internal NodeText RateText => rateText;
        internal bool DrawsRate => showsRate;
        internal LabelState RateLabel => rate.State(context);
        internal bool ShowsInserterSegment => showsInserter;
        internal string InserterCountText => showsInserter ? inserterText.Text : "";
        internal bool IsInserterFixed => showsInserter && inserterCount?.Fixed is not null;
        internal bool IsInserterError => showsInserter && inserterCount is { IsShort: true };
        internal NodeText InserterText => inserterText;
        internal SKRect InserterDivider => showsInserter && !IsInserterFixed ? ToGraph(dividerRect) : SKRect.Empty;
        internal SKRect InserterCapsule => IsInserterFixed ? ToGraph(capsuleRect) : SKRect.Empty;
        internal SKRect InserterIconRect => showsInserter ? ToGraph(inserterIconRect) : SKRect.Empty;
        internal bool ShowsCargoSegment => showsCargo;
        internal string CargoText => showsCargo ? inserterText.Text : "";
        internal NodeText CargoTextNode => inserterText;
        internal SKColor CargoGlyphColor => cargoGlyphColor;
        internal SKRect CargoDivider => showsCargo ? ToGraph(dividerRect) : SKRect.Empty;
        internal SKRect CargoIconRect => showsCargo ? ToGraph(inserterIconRect) : SKRect.Empty;
        internal const float CargoGlyphStroke = 2;

        public string AutomationName {
            get {
                if (IsPull)
                    return NetworkNodeElement.PullTabName(node);
                if (IsLaunchCap)
                    return (node as RocketSiloNodeElement)?.LaunchCapSpoken ?? "";
                if (CargoPerRocket is int perRocket)
                    return node.SolveState == NodeSolveState.NeverSolved ? $"Cargo, {Item.FriendlyName ?? ""}, not yet solved"
                        : $"Cargo, {Item.FriendlyName ?? ""}, {NodeCardPainter.Number(rateValue)} per {NodeCardPainter.UnitWord(context.RateUnit)} in, {perRocket} per rocket";
                string lead = $"{Item.FriendlyName ?? ""}, {(LinkType == LinkType.Output ? "output" : "input")}";
                if (node.SolveState == NodeSolveState.NeverSolved)
                    return lead + ", not yet solved";
                if (inserterCount is { Inserter: not null } count) {
                    string spoken = $"{Item.FriendlyName ?? ""}, {NodeCardPainter.Rate(rateValue, context.RateUnit)} in, {PerMachineText(count)}, {count.Inserter.FriendlyName}";
                    return spoken + (count.Fixed is not null ? ", fixed" : "") + (count.IsShort ? ", short" : stroke == TabStroke.Short ? ", short of supply" : "");
                }
                if (node is NetworkNodeElement networkNode)
                    return networkNode.SpokenTab(this, rateValue);
                string text = $"{lead}, {NodeCardPainter.Number(rateValue)} per {NodeCardPainter.UnitWord(context.RateUnit)}";
                return stroke switch {
                    TabStroke.Overproduced => text + ", overproducing",
                    TabStroke.Short => text + ", short of supply",
                    _ => text,
                };
            }
        }

        private static string PerMachineText(InputInserterCount count) =>
            $"{count.PerMachine.ToString(DisplayCulture.Format)} per machine, {count.Total.ToString(DisplayCulture.Format)} in total";

        public void UpdateValues(double recipeRate, double outputRate, bool isOverproduced, bool isShort) {
            rateValue = recipeRate;
            stroke = isOverproduced ? TabStroke.Overproduced : isShort ? TabStroke.Short : TabStroke.Regular;
            rate.Set(node.SolveState == NodeSolveState.NeverSolved ? LogisticsText.Unsolved : NodeCardPainter.Rate(recipeRate, context.RateUnit), context);
            Layout();
        }

        private void Layout() {
            CanvasTokens tokens = TokenBridge.Current;
            if (IsPull || IsLaunchCap || preview) {
                Width = Height = (int)Math.Round(tokens.NodeTabHeight);
                showsRate = false;
                return;
            }
            int weight = tokens.CanvasEmphasizedWeight;
            showsRate = context.IsTextLegible(tokens.CanvasFontSize);
            float textWidth = NodeCardPainter.Measure(rate.Text, tokens.CanvasFontSize, weight);
            float textInset = tokens.NodeGapTight + tokens.NodeTabIcon + tokens.Space1;
            (inserterCount, showsInserter) = InserterNow();
            showsCargo = CargoNow();
            bool segmentShown = showsInserter || showsCargo;
            float glyph = showsCargo ? tokens.Glyph10 : tokens.GlyphMicro;
            string countText = showsCargo ? CargoPerRocket!.Value.ToString(DisplayCulture.Format) : showsInserter ? CountText() : "";
            float countWidth = segmentShown ? NodeCardPainter.Measure(countText, tokens.CanvasFontSize, weight) : 0;
            bool isFixed = inserterCount?.Fixed is not null;
            float capsule = tokens.Space05 + glyph + tokens.NodeGapTight + countWidth + tokens.Space1;
            float segment = !segmentShown ? 0
                : tokens.Space05 + (isFixed ? capsule : 1 + tokens.Space15 + glyph + tokens.NodeGapTight + countWidth);
            Width = (int)Math.Ceiling(Math.Max(tokens.NodeTabMinWidth, textInset + textWidth + segment + tokens.Space15));
            Height = (int)Math.Round(tokens.NodeTabHeight);
            float textLeft = (-Width / 2f) + textInset;
            var rect = new SKRect(textLeft, -Height / 2f, textLeft + textWidth, Height / 2f);
            bool stale = node.SolveState == NodeSolveState.Stale;
            rateText = stale
                ? new NodeText(NodeTextRole.TabRate, rate.Text, rect, tokens.CanvasFontSize, weight, tokens.TextSecondary, Italic: true)
                : new NodeText(NodeTextRole.TabRate, rate.Text, rect, tokens.CanvasFontSize, weight, stroke == TabStroke.Short ? tokens.Error : tokens.Text);
            if (!segmentShown)
                return;
            float start = textLeft + textWidth + tokens.Space05, half = InserterHeight / 2;
            float iconLeft;
            if (isFixed) {
                capsuleRect = new SKRect(start, -half, start + capsule, half);
                dividerRect = SKRect.Empty;
                iconLeft = start + tokens.Space05;
            } else {
                dividerRect = new SKRect(start, -half, start + 1, half);
                capsuleRect = SKRect.Empty;
                iconLeft = start + 1 + tokens.Space15;
            }
            inserterIconRect = new SKRect(iconLeft, -glyph / 2, iconLeft + glyph, glyph / 2);
            float countLeft = iconLeft + glyph + tokens.NodeGapTight;
            var countRect = new SKRect(countLeft, -Height / 2f, countLeft + countWidth, Height / 2f);
            SKColor color = InserterColor(tokens);
            inserterText = new NodeText(NodeTextRole.TabRate, countText, countRect, tokens.CanvasFontSize, weight, color, Italic: stale);
            cargoGlyphColor = tokens.TextSecondary;
        }

        private const float InserterHeight = 14, MinInserterZoom = 0.5f;

        private bool CargoNow() {
            if (CargoPerRocket is null)
                return false;
            float zoom = context.ExportViewScale ?? context.Viewport.ViewScale;
            return context.IsTextLegible(TokenBridge.Current.CanvasFontSize) && context.LevelOfDetail != LevelOfDetail.Low && zoom >= MinInserterZoom;
        }

        private (InputInserterCount? Count, bool Shown) InserterNow() {
            if (LinkType != LinkType.Input || node is not RecipeNodeElement recipe || Item.Item is IFluid || CargoPerRocket is not null)
                return (null, false);
            InputInserterCount? count = recipe.InserterCountFor(Item);
            float zoom = context.ExportViewScale ?? context.Viewport.ViewScale;
            bool shown = count?.Inserter is not null && context.IsTextLegible(TokenBridge.Current.CanvasFontSize) && context.IsLogisticsLayerShown
                && context.LevelOfDetail != LevelOfDetail.Low && zoom >= MinInserterZoom;
            return (count, shown);
        }

        internal int InserterSignature() {
            if (CargoPerRocket is int perRocket)
                return HashCode.Combine(CargoNow(), perRocket);
            (InputInserterCount? count, bool shown) = InserterNow();
            return count is null ? 0 : HashCode.Combine(shown, count.Inserter?.Name, count.PerMachine, count.Fixed, count.IsShort, count.Stale, context.IsLogisticsLayerShown);
        }

        private string CountText() =>
            node.SolveState == NodeSolveState.NeverSolved ? LogisticsText.Unsolved : inserterCount!.PerMachine.ToString(DisplayCulture.Format);

        private SKColor InserterColor(CanvasTokens tokens) =>
            IsInserterError ? tokens.Error
            : IsInserterFixed ? tokens.AccentText
            : node.SolveState == NodeSolveState.Stale ? tokens.TextSecondary
            : tokens.Text;

        private SKRect ToGraph(SKRect local) {
            Point centre = LocalToGraph(new Point(0, 0));
            local.Offset(centre.X, centre.Y);
            return local;
        }

        public TabGeometry TabGeometry() {
            CanvasTokens tokens = TokenBridge.Current;
            Point centre = LocalToGraph(new Point(0, 0));
            float width = showsRate ? Width : Height;
            SKRect rect = SKRect.Create(centre.X - (width / 2f), centre.Y - (Height / 2f), width, Height);
            if (IsLaunchCap)
                return new TabGeometry(rect, Height / 2f, NodeCardPainter.CardStrokeWidth, tokens.Border, tokens.WellBackground, tokens.NodeTabOverhang);
            if (IsPull) {
                SKColor pullFill = !context.IsExporting && ReferenceEquals(context.HoveredTab, this) ? tokens.ControlBackgroundHover : SKColor.Empty;
                return new TabGeometry(rect, tokens.NodeTabRadius, NodeCardPainter.TabStrokeWidth, tokens.NodeTabBorder, pullFill, tokens.NodeTabOverhang, PullDash);
            }
            if (!context.IsExporting && ReferenceEquals(context.ArmedTab, this))
                return new TabGeometry(rect, tokens.NodeTabRadius, ArmedStrokeWidth, tokens.Accent, tokens.AccentSoft, tokens.NodeTabOverhang);
            SKColor strokeColor = stroke switch {
                TabStroke.Overproduced => tokens.Warning,
                TabStroke.Short => tokens.Error,
                _ => tokens.NodeTabBorder,
            };
            SKColor fill = !context.IsExporting && ReferenceEquals(context.HoveredTab, this) ? tokens.ControlBackgroundHover : tokens.WellBackground;
            float[]? dash = stroke == TabStroke.Overproduced ? NodeCardPainter.FlowDash : null;
            return new TabGeometry(rect, tokens.NodeTabRadius, NodeCardPainter.TabStrokeWidth, strokeColor, fill, tokens.NodeTabOverhang, dash);
        }

        private const float ArmedStrokeWidth = 2;
        private static readonly float[] PullDash = [3, 2];

        public Point GetConnectionPoint() =>
            (LinkType == LinkType.Input && nodeViewModel.NodeDirection == NodeDirection.Up) || (LinkType == LinkType.Output && nodeViewModel.NodeDirection == NodeDirection.Down)
                ? LocalToGraph(new Point(0, Height / 2))
                : LocalToGraph(new Point(0, -Height / 2));

        protected override void Draw(SKCanvas canvas, NodeDrawingStyle style) {
            if ((style != NodeDrawingStyle.Regular && style != NodeDrawingStyle.PrintStyle) || HideItemTab)
                return;

            TabGeometry geometry = TabGeometry();
            CanvasTokens tokens = TokenBridge.Current;
            if (IsPull) {
                DrawPull(canvas, geometry, tokens);
                return;
            }
            if (IsLaunchCap) {
                DrawLaunchCap(canvas, geometry, tokens);
                return;
            }
            NodeCardPainter.DrawRoundedBox(canvas, geometry.Rect, geometry.Radius, geometry.Fill, geometry.StrokeWidth, geometry.Stroke, geometry.Dash);

            float iconLeft = showsRate ? geometry.Rect.Left + tokens.NodeGapTight : geometry.Rect.MidX - (tokens.NodeTabIcon / 2);
            NodeCardPainter.DrawIcon(canvas, Item.Icon ?? IconCache.UnknownIcon, SKRect.Create(iconLeft, geometry.Rect.MidY - (tokens.NodeTabIcon / 2), tokens.NodeTabIcon, tokens.NodeTabIcon));
            if (!showsRate)
                return;
            Point centre = LocalToGraph(new Point(0, 0));
            NodeCardPainter.DrawLabel(canvas, rateText, centre.X, centre.Y, rate.State(context));
            if (showsInserter || showsCargo)
                PaintInserter(canvas, tokens, centre);
        }

        private static void DrawLaunchCap(SKCanvas canvas, TabGeometry geometry, CanvasTokens tokens) {
            NodeCardPainter.DrawRoundedBox(canvas, geometry.Rect, geometry.Radius, geometry.Fill, geometry.StrokeWidth, geometry.Stroke);
            float glyph = tokens.GlyphMicro;
            NodeCardPainter.DrawGlyph(canvas, "Kit.Glyph.Rocket", SKRect.Create(geometry.Rect.MidX - (glyph / 2), geometry.Rect.MidY - (glyph / 2), glyph, glyph), tokens.TextSecondary);
        }

        private void DrawPull(SKCanvas canvas, TabGeometry geometry, CanvasTokens tokens) {
            if (Opacity <= 0)
                return;
            if (Opacity < 1)
                NodeCardPainter.BeginOpacityLayer(canvas, Opacity);
            NodeCardPainter.DrawRoundedBox(canvas, geometry.Rect, geometry.Radius, geometry.Fill, geometry.StrokeWidth, geometry.Stroke, geometry.Dash);
            float glyph = tokens.GlyphMicro;
            NodeCardPainter.FillGlyph(canvas, "Kit.Glyph.Plus", SKRect.Create(geometry.Rect.MidX - (glyph / 2), geometry.Rect.MidY - (glyph / 2), glyph, glyph), tokens.TextSecondary);
            if (Opacity < 1)
                canvas.Restore();
        }

        private void PaintInserter(SKCanvas canvas, CanvasTokens tokens, Point centre) {
            if (IsInserterFixed)
                NodeCardPainter.DrawChip(canvas, ToGraph(capsuleRect), tokens);
            else
                NodeCardPainter.DrawRoundedBox(canvas, ToGraph(dividerRect), 0, tokens.Border, 0, tokens.Border);
            SKRect icon = ToGraph(inserterIconRect);
            if (showsCargo)
                NodeCardPainter.DrawGlyph(canvas, "Kit.Glyph.Rocket", icon, cargoGlyphColor, CargoGlyphStroke);
            else if (inserterCount?.Inserter?.Icon is { } bitmap && !ReferenceEquals(bitmap, DataCache.UnknownIcon))
                NodeCardPainter.DrawIcon(canvas, bitmap, icon);
            else
                NodeCardPainter.DrawGlyph(canvas, "Kit.Glyph.Inserter", icon, inserterText.Color, 1.5f);
            NodeCardPainter.DrawText(canvas, inserterText, centre.X, centre.Y);
        }

        public override bool ContainsPoint(Point graphPoint) => !IsLaunchCap && base.ContainsPoint(graphPoint);

        public override List<TooltipInfo> GetToolTips(Point graphPoint) {
            if (Parent is not BaseNodeElement)
                return [];
            if (IsPull)
                return [new TooltipInfo(context.Viewport.GraphToScreen(GetConnectionPoint()), Direction.Up, NetworkNodeElement.PullTabName(node))];

            //RecipeNodeViewModel ingredient/product naming and LinkChecker temperature-range resolution are
            //deferred (RecipeNodeElement and its session-backed link resolution aren't ported yet); both fall
            //back to the plain item name until those land.
            string tooltipText = (node as RocketSiloNodeElement)?.CargoTooltip(this, rateValue) ?? InserterTooltip() ?? Item.FriendlyName ?? "";

            Direction direction = (LinkType == LinkType.Input && nodeViewModel.NodeDirection == NodeDirection.Up) || (LinkType == LinkType.Output && nodeViewModel.NodeDirection == NodeDirection.Down)
                ? Direction.Up
                : Direction.Down;

            return [
                new TooltipInfo(context.Viewport.GraphToScreen(GetConnectionPoint()), direction, tooltipText),
                new TooltipInfo(new Avalonia.Point(10, 10), Direction.None, "Drag to create a new connection.\nRight click for options.")
            ];
        }

        private string? InserterTooltip() {
            if (LinkType != LinkType.Input || node.SolveState == NodeSolveState.NeverSolved || !context.IsLogisticsLayerShown
                || node is not RecipeNodeElement recipe || Item.Item is IFluid || recipe.InserterCountFor(Item) is not { Inserter: not null } count)
                return null;
            string text = $"{Item.FriendlyName ?? ""}: {NodeCardPainter.Rate(rateValue, context.RateUnit)} in\n{PerMachineText(count)} ({count.Inserter!.FriendlyName})";
            if (count.Fixed is not null)
                text += "\nFixed.";
            if (count.IsLimited)
                text += $"\nInserter-limited: the node needs {NodeCardPainter.Number(count.Buildings)} buildings instead of {NodeCardPainter.Number(count.BuildingsWithoutCap)}.";
            return text;
        }

        //Ports ItemTabElement.MouseUp's right-click body (reference §4d): a single "Delete connections" item
        //covering every link on this node for this item+direction, disabled when there are none.
        public List<MenuEntry> BuildRightClickMenu() {
            if (IsPull)
                return [];
            var connections = new List<LinkId>(Links.Select(l => l.Id));
            return [
                MenuEntry.Item("Delete connections", () => {
                    foreach (LinkId linkId in connections)
                        context.Editor?.DeleteLink(linkId);
                    context.Editor?.Graph.UpdateNodeValues();
                }, enabled: connections.Count > 0)
            ];
        }
    }
}
