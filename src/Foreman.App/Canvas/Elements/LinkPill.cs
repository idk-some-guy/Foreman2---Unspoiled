using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.App.Canvas.KitSkia;
using Foreman.App.Views.Logistics;
using Foreman.App.Views.Networks;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using SkiaSharp;
using System;
using System.Collections.Generic;

namespace Foreman.App.Canvas.Elements {
    internal readonly record struct PillSlot(IReadOnlyList<SKPoint> Path, float Along, SKSize Size);

    internal readonly record struct PillPlacement(bool Visible, float Slide, SKRect Bounds);

    internal sealed class LinkPill(LinkElement link, NodeElementContext context) {
        private enum Shape { None, Count, Over, Badge, Mark, Dot, Short }

        private const float MinZoom = 0.5f, MarkSize = 16, MarkRadius = 5, DotSize = 10, MinPathMargin = 24, SlideStep = 8;
        private static readonly float[] Slides = [0, SlideStep, -SlideStep, 2 * SlideStep, -2 * SlideStep, 3 * SlideStep, -3 * SlideStep];

        private readonly LabelFade label = new();
        private LinkCount? count;
        private NetworkLinkCount? networkCount;
        private Shape shape, baseShape;
        private bool classified;
        private CanvasTokens? classifiedTokens;
        private TransportKind classifiedTransport;
        private SKSize baseSize;
        private IReadOnlyList<SKPoint>? anchoredLine;
        private float pathLength, anchor;
        private SKBitmap? iconBitmap;
        private float textWidth;

        public SKRect Bounds { get; private set; }
        public SKRect HitBounds => IsVisible || IsDot ? SKRect.Inflate(Bounds, 2, 2) : SKRect.Empty;
        public string? Text { get; private set; }
        public string? IconKey { get; private set; }
        public bool ShowsShareGlyph => shape == Shape.Count && count?.SharesWith is not null;
        public bool IsFixed => shape == Shape.Count && count is { NeverSolved: false, Fixed: not null };
        public bool IsOver => baseShape == Shape.Over && shape is Shape.Over or Shape.Dot;
        public bool IsShort => baseShape == Shape.Short;
        public bool IsStale => count is { Stale: true, NeverSolved: false };
        public bool IsMark => shape == Shape.Mark;
        public bool IsBadge => shape == Shape.Badge;
        public bool IsDot => shape == Shape.Dot;
        public bool IsVisible { get; private set; }
        public float Slide { get; private set; }

        internal IReadOnlyList<SKPoint>? Path { get; private set; }
        internal float Along { get; private set; }
        internal SKSize Size { get; private set; }
        internal bool Wanted { get; private set; }

        private float Zoom => context.ExportViewScale ?? context.Viewport.ViewScale;

        public void Refresh() {
            CanvasTokens tokens = TokenBridge.Current;
            LinkCount? current = link.Count;
            NetworkLinkCount? currentNetwork = link.NetworkCount;
            TransportKind transport = current?.Kind ?? link.DomainLink?.EffectiveTransport ?? TransportKind.Belt;
            if (!classified || !ReferenceEquals(current, count) || !ReferenceEquals(currentNetwork, networkCount) || !ReferenceEquals(tokens, classifiedTokens) || transport != classifiedTransport) {
                (classified, classifiedTokens, classifiedTransport, count, networkCount) = (true, tokens, transport, current, currentNetwork);
                Classify(tokens, transport);
                baseSize = new SKSize(Width(tokens), tokens.NodeBadgeHeight);
            }
            shape = baseShape is Shape.Over or Shape.Short && Zoom < MinZoom ? Shape.Dot : baseShape;

            IReadOnlyList<SKPoint> line = link.Polyline;
            if (!ReferenceEquals(line, anchoredLine)) {
                anchoredLine = line;
                pathLength = LinkRouter.Length(line);
                anchor = Anchor(line, pathLength);
            }
            Path = line;
            Along = shape is Shape.None or Shape.Dot ? pathLength / 2 : anchor;
            Size = shape switch {
                Shape.Mark => new SKSize(MarkSize, MarkSize),
                Shape.Dot => new SKSize(DotSize, DotSize),
                _ => baseSize,
            };

            bool layer = context.IsLogisticsLayerShown || shape is Shape.Over or Shape.Short;
            bool detail = context.PillDetailAllowed && context.LevelOfDetail != LevelOfDetail.Low;
            Wanted = link.Visible && shape is Shape.Count or Shape.Over or Shape.Badge or Shape.Mark or Shape.Short
                && Zoom >= MinZoom && detail && layer && pathLength >= Size.Width + MinPathMargin;
            Slide = 0;
            Bounds = RectAt(new PillSlot(line, Along, Size), 0);
            IsVisible = false;
        }

        internal void Apply(PillPlacement placement) {
            IsVisible = placement.Visible;
            Slide = placement.Slide;
            Bounds = placement.Bounds;
        }

        private void Classify(CanvasTokens tokens, TransportKind transport) {
            LinkCount? current = count;
            Text = null;
            IconKey = null;
            iconBitmap = null;
            if (networkCount is { ShortPerSec: > 0 } shortCount && transport is TransportKind.Train or TransportKind.Bots) {
                baseShape = Shape.Short;
                Text = NetworkText.ShortText(shortCount.ShortPerSec, context.RateUnit);
                IconKey = transport == TransportKind.Train ? "Kit.Glyph.Train" : "Kit.Glyph.Bots";
            } else if (current is not null && LogisticsText.IsOver(current)) {
                baseShape = Shape.Over;
                Text = LogisticsText.OverText(current);
                IconKey = "Kit.Glyph.Node.Over";
            } else {
                switch (transport) {
                    case TransportKind.Train:
                    case TransportKind.Bots:
                        baseShape = Shape.Mark;
                        IconKey = transport == TransportKind.Train ? "Kit.Glyph.Train" : "Kit.Glyph.Bots";
                        break;
                    case TransportKind.Pipeline:
                        baseShape = current is { PipeLimitExceeded: true } ? Shape.Badge : Shape.None;
                        Text = baseShape == Shape.Badge ? "Pipe limit" : null;
                        break;
                    default:
                        Text = LogisticsText.PillText(current);
                        baseShape = Text is null ? Shape.None : Shape.Count;
                        if (baseShape == Shape.Count)
                            ResolveEntityIcon(transport, current);
                        break;
                }
            }
            shape = baseShape;
            if (Text is null)
                return;
            label.Set(Text, context);
            textWidth = NodeCardPainter.Measure(Text, tokens.CanvasFontSize, tokens.CanvasEmphasizedWeight);
        }

        private void ResolveEntityIcon(TransportKind transport, LinkCount? current) {
            IDataObjectBase? entity = transport == TransportKind.Pumped ? current?.Pump : current?.Belt;
            if (entity is not null && !ReferenceEquals(entity.Icon, DataCache.UnknownIcon)) {
                iconBitmap = entity.Icon;
                IconKey = entity.Name;
                return;
            }
            IconKey = transport == TransportKind.Pumped ? "Kit.Glyph.Pump" : "Kit.Glyph.Belt";
        }

        private float Width(CanvasTokens tokens) {
            float pad = tokens.Space15, lead = tokens.NodeGapTight, gap = tokens.Space1;
            return shape switch {
                Shape.Count => MathF.Ceiling(lead + tokens.GlyphMicro + gap + textWidth + (ShowsShareGlyph ? tokens.NodeGapTight + tokens.Glyph10 : 0) + pad),
                Shape.Over => MathF.Ceiling(lead + tokens.Glyph10 + gap + textWidth + pad),
                Shape.Short => MathF.Ceiling(lead + tokens.Glyph10 + gap + tokens.Glyph10 + gap + textWidth + pad),
                Shape.Badge => MathF.Ceiling((2 * tokens.Space15) + tokens.Glyph10 + tokens.NodeGapTight + textWidth),
                _ => 0,
            };
        }

        private float Anchor(IReadOnlyList<SKPoint> line, float length) {
            if (link.ViewModel.Routing != Foreman.Models.LinkRouting.Orthogonal)
                return length / 2;
            float low = length * 0.3f, high = length * 0.7f, bestLength = 0, best = length / 2;
            foreach (RouteSegment segment in link.PathSegments()) {
                if (segment.ArcRadius != 0)
                    continue;
                float a = LinkRouter.AlongLength(line, segment.From), b = LinkRouter.AlongLength(line, segment.To);
                (a, b) = (Math.Min(a, b), Math.Max(a, b));
                float from = Math.Max(a, low), to = Math.Min(b, high);
                if (to - from > bestLength) {
                    bestLength = to - from;
                    best = (from + to) / 2;
                }
            }
            return best;
        }

        internal static PillPlacement[] Resolve(IReadOnlyList<PillSlot> slots) {
            var result = new PillPlacement[slots.Count];
            Resolve(slots, result, []);
            return result;
        }

        internal static void Resolve(IReadOnlyList<PillSlot> slots, PillPlacement[] result, List<SKRect> placed) {
            placed.Clear();
            for (int i = 0; i < slots.Count; i++) {
                result[i] = new PillPlacement(false, 0, RectAt(slots[i], 0));
                foreach (float slide in Slides) {
                    SKRect rect = RectAt(slots[i], slide);
                    if (Overlaps(placed, rect))
                        continue;
                    result[i] = new PillPlacement(true, slide, rect);
                    placed.Add(rect);
                    break;
                }
            }
        }

        private static bool Overlaps(List<SKRect> placed, SKRect rect) {
            for (int i = 0; i < placed.Count; i++)
                if (placed[i].IntersectsWith(rect))
                    return true;
            return false;
        }

        private static SKRect RectAt(PillSlot slot, float slide) {
            SKPoint centre = LinkRouter.PointAt(slot.Path, slot.Along + slide);
            return SKRect.Create(MathF.Round(centre.X - (slot.Size.Width / 2)), MathF.Round(centre.Y - (slot.Size.Height / 2)), slot.Size.Width, slot.Size.Height);
        }

        public void Paint(SKCanvas canvas) {
            if (!IsVisible && !IsDot)
                return;
            CanvasTokens tokens = TokenBridge.Current;
            float opacity = shape is Shape.Over or Shape.Dot or Shape.Short ? 1f : context.LogisticsOpacity;
            if (opacity <= 0)
                return;
            if (opacity < 1)
                NodeCardPainter.BeginOpacityLayer(canvas, opacity);
            switch (shape) {
                case Shape.Dot:
                    NodeCardPainter.DrawPip(canvas, Bounds, tokens.Error);
                    break;
                case Shape.Badge:
                    NodeCardPainter.DrawBadge(canvas, Bounds, new NodeBadge(NodeBadgeKind.Warning, Text ?? ""), tokens, true);
                    break;
                case Shape.Mark:
                    PaintMark(canvas, tokens);
                    break;
                case Shape.Short:
                    PaintShort(canvas, tokens);
                    break;
                default:
                    PaintCount(canvas, tokens);
                    break;
            }
            if (opacity < 1)
                canvas.Restore();
        }

        private void PaintMark(SKCanvas canvas, CanvasTokens tokens) {
            bool hovered = link.IsHovered && !context.IsExporting;
            NodeCardPainter.DrawRoundedBox(canvas, Bounds, MarkRadius, hovered ? tokens.ControlBackgroundHover : tokens.WellBackground, NodeCardPainter.CardStrokeWidth, tokens.NodeTabBorder);
            float x = Bounds.MidX - (tokens.Glyph10 / 2), y = Bounds.MidY - (tokens.Glyph10 / 2);
            NodeCardPainter.DrawGlyph(canvas, IconKey!, SKRect.Create(x, y, tokens.Glyph10, tokens.Glyph10), tokens.TextSecondary, tokens.NodeBadgeStroke);
            PaintStates(canvas, tokens, MarkRadius);
        }

        private void PaintShort(SKCanvas canvas, CanvasTokens tokens) {
            bool hovered = link.IsHovered && !context.IsExporting;
            float radius = Math.Min(tokens.PillRadius, Bounds.Height / 2);
            NodeCardPainter.DrawRoundedBox(canvas, Bounds, radius, hovered ? tokens.ControlBackgroundHover : tokens.WellBackground, 0, tokens.Error);
            NodeCardPainter.StrokeInside(canvas, Bounds, radius, NodeCardPainter.CardStrokeWidth, tokens.Error);

            float x = Bounds.Left + tokens.NodeGapTight;
            NodeCardPainter.DrawGlyph(canvas, IconKey!, SKRect.Create(x, Bounds.MidY - (tokens.Glyph10 / 2), tokens.Glyph10, tokens.Glyph10), tokens.TextSecondary, tokens.NodeBadgeStroke);
            x += tokens.Glyph10 + tokens.Space1;
            NodeCardPainter.DrawGlyph(canvas, "Kit.Glyph.Node.Short", SKRect.Create(x, Bounds.MidY - (tokens.Glyph10 / 2), tokens.Glyph10, tokens.Glyph10), IsStale ? tokens.TextTertiary : tokens.Error, tokens.NodeBadgeStroke);
            x += tokens.Glyph10 + tokens.Space1;

            var text = new NodeText(NodeTextRole.Badge, Text ?? "", new SKRect(x, Bounds.Top, x + textWidth, Bounds.Bottom), tokens.CanvasFontSize, tokens.CanvasEmphasizedWeight, IsStale ? tokens.TextSecondary : tokens.Error, IsStale);
            NodeCardPainter.DrawLabel(canvas, text, 0, 0, label.State(context));
            PaintStates(canvas, tokens, radius);
        }

        private void PaintCount(SKCanvas canvas, CanvasTokens tokens) {
            bool over = shape == Shape.Over;
            bool hovered = link.IsHovered && !context.IsExporting;
            float radius = Math.Min(tokens.PillRadius, Bounds.Height / 2);
            SKColor fill = hovered ? tokens.ControlBackgroundHover : tokens.WellBackground;
            SKColor border = over ? tokens.Error : tokens.NodeTabBorder;
            NodeCardPainter.DrawRoundedBox(canvas, Bounds, radius, fill, 0, border);
            if (IsFixed && !hovered)
                NodeCardPainter.DrawChip(canvas, Bounds, tokens);
            NodeCardPainter.StrokeInside(canvas, Bounds, radius, NodeCardPainter.CardStrokeWidth, border);

            float x = Bounds.Left + tokens.NodeGapTight;
            float iconSize = over ? tokens.Glyph10 : tokens.GlyphMicro;
            SKRect iconBox = SKRect.Create(x, Bounds.MidY - (iconSize / 2), iconSize, iconSize);
            if (iconBitmap is not null)
                NodeCardPainter.DrawIcon(canvas, iconBitmap, iconBox);
            else if (IconKey is not null)
                NodeCardPainter.DrawGlyph(canvas, IconKey, iconBox, over ? tokens.Error : tokens.Text, over ? tokens.NodeBadgeStroke : 1.5f);
            x += iconSize + tokens.Space1;

            SKColor textColor = over ? tokens.Error : IsFixed ? tokens.AccentText : IsStale ? tokens.TextSecondary : tokens.Text;
            var text = new NodeText(NodeTextRole.Badge, Text ?? "", new SKRect(x, Bounds.Top, x + textWidth, Bounds.Bottom), tokens.CanvasFontSize, tokens.CanvasEmphasizedWeight, textColor, IsStale);
            NodeCardPainter.DrawLabel(canvas, text, 0, 0, label.State(context));
            if (ShowsShareGlyph)
                NodeCardPainter.DrawGlyph(canvas, "Kit.Glyph.Share", SKRect.Create(x + textWidth + tokens.NodeGapTight, Bounds.MidY - (tokens.Glyph10 / 2), tokens.Glyph10, tokens.Glyph10), tokens.TextSecondary, tokens.NodeBadgeStroke);
            PaintStates(canvas, tokens, radius);
        }

        private void PaintStates(SKCanvas canvas, CanvasTokens tokens, float radius) {
            if (context.IsExporting)
                return;
            if (link.IsSelected || link.IsFocused)
                NodeCardPainter.StrokeInside(canvas, Bounds, radius, NodeCardPainter.TabStrokeWidth, tokens.NodeSelected);
            if (!link.IsFocused)
                return;
            float width = tokens.FocusRingWidth;
            float centre = 2 + (width / 2);
            NodeCardPainter.DrawRing(canvas, new RingGeometry(SKRect.Inflate(Bounds, centre, centre), radius + centre, width, tokens.FocusRing, null));
        }
    }
}
