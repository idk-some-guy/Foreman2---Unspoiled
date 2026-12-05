using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Mac.Canvas.KitSkia;
using Foreman.Mac.Kit;
using Foreman.Mac.Views.Networks;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace Foreman.Mac.Canvas.Elements {
    public sealed class NetworkNodeElement : BaseNodeElement {
        private const float PullGap = 6, MinPullZoom = 0.5f, TitleGlyphRadius = 5;

        private readonly Dictionary<(LinkType, ItemQualityPair), ItemTabElement> previews = [];
        private ItemTabElement? pullTab;
        private bool pullEligible, pullWanted;
        private float pullOpacity, pullFrom;
        private TimeSpan pullStart;
        private DetailState detail = new("", false, false, null);
        private SKRect detailRect;

        private readonly record struct DetailState(string Text, bool Italic, bool Quiet, string? Tooltip);

        public NetworkNodeElement(NodeElementContext context, INetworkNodeViewModel viewModel) : base(context, viewModel) {
            Width = MinWidth;
            Height = BaseSimpleHeight;
        }

        private INetworkNodeViewModel NetworkViewModel => (INetworkNodeViewModel)ViewModel;
        private Network? Network => NetworkViewModel.Network;
        private NetworkNode? Domain => Context.DomainNodeLookup?.Invoke(ViewModel.Id) as NetworkNode;
        private bool IsBots => Network?.Kind == NetworkKind.Bots;

        internal string NetworkName => Network?.Name ?? "";
        internal string TitleGlyphKey => IsBots ? "Kit.Glyph.Bots" : "Kit.Glyph.Train";
        internal string DetailText => detail.Text;
        internal bool IsDetailItalic => detail.Italic;
        internal string? DetailTooltip => detail.Tooltip;
        internal bool IsDropTarget => ReferenceEquals(Context.DropTarget, this);
        internal ItemTabElement? PullTab => pullWanted && pullTab is not null && SubElements.Contains(pullTab) ? pullTab : null;
        internal float PullTabOpacity => pullOpacity;

        internal override bool ShowsDropTarget => IsDropTarget && !Context.IsExporting;

        protected override string DisplayName => Network?.Name ?? "No network";
        protected override SKBitmap? TitleIcon => null;
        protected override SKBitmap? NodeIcon() => null;
        protected override SKColor StripColor(CanvasTokens tokens) => tokens.NodeNetwork;

        protected override bool ShowsShortBadge => Domain is { } domain && Context.Networks.For(domain) is { IsShort: true };

        protected override bool OutputTabShort(ItemQualityPair item) => ShortPerSec(item) > 0;

        internal override IReadOnlyList<ItemTabElement> ItemTabs => PullTab is { } pull ? [.. OutputTabs, pull, .. InputTabs] : base.ItemTabs;

        internal static string PullTabName(BaseNodeElement node) => "Pull an item from " + (node as NetworkNodeElement)?.NetworkName;

        internal SKRect TitleGlyphRect() {
            SKRect box = TitleIconRect();
            float size = Tokens.Glyph16;
            return SKRect.Create(box.MidX - (size / 2), box.MidY - (size / 2), size, size);
        }

        protected override void UpdateState() {
            Height = BaseSimpleHeight;
            SyncTabs();
            pullEligible = ComputePullEligible();
            if (pullEligible && pullTab is null) {
                pullTab = new ItemTabElement(default, LinkType.Output, Context, this, TabVariant.Pull);
                SubElements.Remove(pullTab);
            }
            base.UpdateState();
        }

        protected override bool TabsStale => Domain is { } domain && !(Matches(InputTabs, domain.InputLinks) && Matches(OutputTabs, domain.OutputLinks));

        private static bool Matches(List<ItemTabElement> tabs, List<NodeLink> links) {
            int distinct = 0;
            for (int i = 0; i < links.Count; i++) {
                ItemQualityPair item = links[i].Item;
                bool seen = false;
                for (int j = 0; j < i && !seen; j++)
                    seen = links[j].Item == item;
                if (seen)
                    continue;
                distinct++;
                bool found = false;
                for (int t = 0; t < tabs.Count && !found; t++)
                    found = tabs[t].Item == item;
                if (!found)
                    return false;
            }
            return distinct == tabs.Count;
        }

        private void SyncTabs() {
            Sync(InputTabs, ViewModel.Inputs, LinkType.Input);
            Sync(OutputTabs, ViewModel.Outputs, LinkType.Output);
        }

        private void Sync(List<ItemTabElement> tabs, IEnumerable<ItemQualityPair> items, LinkType type) {
            HashSet<ItemQualityPair> wanted = [.. items];
            foreach (ItemTabElement stale in tabs.Where(tab => !wanted.Contains(tab.Item)).ToList()) {
                tabs.Remove(stale);
                stale.Dispose();
            }
            foreach (ItemQualityPair item in wanted.Where(item => tabs.All(tab => tab.Item != item)))
                tabs.Add(new ItemTabElement(item, type, Context, this));
        }

        private bool ComputePullEligible() =>
            Domain is { Network: { } network } domain && domain.MyGraph.ItemsOn(network).Any(item => !domain.Outputs.Contains(item));

        private double ShortPerSec(ItemQualityPair item) {
            if (Domain is not { } domain)
                return 0;
            double total = 0;
            for (int i = 0; i < domain.OutputLinks.Count; i++)
                if (domain.OutputLinks[i].Item == item && Context.Networks.For(domain.OutputLinks[i]) is { } count)
                    total += count.ShortPerSec;
            return total;
        }

        internal string SpokenTab(ItemTabElement tab, double rate) =>
            NetworkText.SpokenTab(tab.Item.FriendlyName ?? "", rate, tab.LinkType == LinkType.Output, tab.LinkType == LinkType.Output ? ShortPerSec(tab.Item) : 0, Context.RateUnit);

        internal override string AutomationName => Domain is { } domain
            ? NetworkText.SpokenNode(domain, CountForDisplay(domain), HasData(domain))
            : "Network node";

        internal override string AutomationHelpText => base.AutomationHelpText + (pullEligible ? ", Pull Item" : "");

        private NetworkNodeCount? CountForDisplay(NetworkNode domain) => SolveState == NodeSolveState.NeverSolved ? null : Context.Networks.For(domain);

        private static bool HasData(NetworkNode domain) => domain.MyGraph.NetworkFigures.HasData;

        private DetailState ComputeDetail() {
            if (Domain is not { } domain)
                return new DetailState("", false, false, null);
            bool hasData = HasData(domain), linked = domain.InputLinks.Count + domain.OutputLinks.Count > 0;
            bool stale = SolveState == NodeSolveState.Stale;
            string text = NetworkText.NodeDetail(domain, CountForDisplay(domain), hasData, stale);
            if (!linked)
                return new DetailState(text, false, true, null);
            if (!hasData)
                return new DetailState(text, true, true, Network is { } network ? NetworkText.NoDataTooltip(Context.DCache?.PresetName ?? "", network.Kind) : null);
            return new DetailState(text, stale, false, null);
        }

        private static readonly Regex Numbers = new(@"\d+(?:[.,]\d+)?", RegexOptions.Compiled);

        private List<(string Text, bool Number)> DetailRuns() {
            if (detail.Quiet || detail.Italic || !Numbers.IsMatch(detail.Text))
                return [(detail.Text, false)];
            var runs = new List<(string, bool)>();
            int at = 0;
            foreach (Match match in Numbers.Matches(detail.Text)) {
                if (match.Index > at)
                    runs.Add((detail.Text[at..match.Index], false));
                runs.Add((match.Value, true));
                at = match.Index + match.Length;
            }
            if (at < detail.Text.Length)
                runs.Add((detail.Text[at..], false));
            return runs;
        }

        private float DetailWidth(CanvasTokens tokens) {
            float width = 0;
            foreach ((string text, bool number) in DetailRuns())
                width += NodeCardPainter.Measure(text, tokens.CanvasFontSize, number ? tokens.CanvasEmphasizedWeight : 400);
            return width;
        }

        private float PullExtra(int tabCount) => pullEligible ? (tabCount > 0 ? PullGap : 0) + TokenBridge.Current.NodeTabHeight : 0;

        private float OutputRun() => TabSpan(OutputTabs) + PullExtra(OutputTabs.Count);

        protected override int ComputeWidth() {
            CanvasTokens tokens = TokenBridge.Current;
            detail = ComputeDetail();
            int tabs = WidthForTabs(Math.Max(OutputRun(), TabSpan(InputTabs)));
            float content = DetailWidth(tokens);
            int row = BadgeWidth(tokens) == 0 ? WidthForTabs(content) : WidthForSubRow(content);
            return Math.Max(tabs, row);
        }

        private protected override void LayoutDetail(CanvasTokens tokens, List<NodeText> laidOut) {
            float rowTop = Top + NodeCardPainter.DetailRowTop(tokens);
            float rowHeight = NodeCardPainter.SubRowHeight * (float)tokens.Scale;
            float x = Left + tokens.NodeInsetSide;
            float right = PlaceBadgeTrailing(tokens, rowTop, rowHeight);
            detailRect = new SKRect(x, rowTop, right, rowTop + rowHeight);
            SKColor color = detail.Quiet ? tokens.TextTertiary : tokens.TextSecondary;
            foreach ((string text, bool number) in DetailRuns()) {
                int weight = number ? tokens.CanvasEmphasizedWeight : 400;
                float width = NodeCardPainter.Measure(text, tokens.CanvasFontSize, weight);
                laidOut.Add(new NodeText(NodeTextRole.Detail, text, new SKRect(x, rowTop, x + width, rowTop + rowHeight), tokens.CanvasFontSize, weight, number ? tokens.Text : color, detail.Italic));
                x += width;
            }
        }

        protected override void AfterTabsPlaced(bool outputsOnTop) {
            CanvasTokens tokens = TokenBridge.Current;
            float extra = PullExtra(OutputTabs.Count);
            int shift = (int)Math.Round(extra / 2);
            foreach (ItemTabElement tab in OutputTabs)
                tab.Location = new Point(tab.Location.X - shift, tab.Location.Y);
            if (pullTab is null)
                return;
            pullTab.Location = new Point((int)Math.Round((OutputRun() / 2) - (tokens.NodeTabHeight / 2)), (int)Math.Round(EdgeCentreY(outputsOnTop, tokens)));
        }

        private float EdgeCentreY(bool topEdge, CanvasTokens tokens) =>
            topEdge ? Top - tokens.NodeTabOverhang + (tokens.NodeTabHeight / 2) : -Top + tokens.NodeTabOverhang - (tokens.NodeTabHeight / 2);

        public override ItemTabElement GetOutputLineItemTab(ItemQualityPair item) {
            RefreshState();
            return OutputTabs.FirstOrDefault(tab => tab.Item == item) ?? Preview(LinkType.Output, item);
        }

        public override ItemTabElement GetInputLineItemTab(ItemQualityPair item) {
            RefreshState();
            return InputTabs.FirstOrDefault(tab => tab.Item == item) ?? Preview(LinkType.Input, item);
        }

        private ItemTabElement Preview(LinkType type, ItemQualityPair item) {
            if (!previews.TryGetValue((type, item), out ItemTabElement? tab)) {
                tab = new ItemTabElement(item, type, Context, this) { Preview = true };
                SubElements.Remove(tab);
                previews[(type, item)] = tab;
            }
            CanvasTokens tokens = TokenBridge.Current;
            bool outputsOnTop = ViewModel.NodeDirection == NodeDirection.Up;
            bool topEdge = (type == LinkType.Output) == outputsOnTop;
            float run = type == LinkType.Output ? OutputRun() : TabSpan(InputTabs);
            float x = run == 0 ? 0 : (run / 2) + PullGap + (tokens.NodeTabHeight / 2);
            tab.Location = new Point((int)Math.Round(x), (int)Math.Round(EdgeCentreY(topEdge, tokens)));
            return tab;
        }

        public override void PrePaint() {
            base.PrePaint();
            UpdatePull();
        }

        private bool PullWanted() {
            if (!pullEligible || Context.IsExporting || !Context.PillDetailAllowed || Context.LevelOfDetail == LevelOfDetail.Low || Context.Viewport.ViewScale < MinPullZoom)
                return false;
            return ReferenceEquals(Context.HoveredNode, this) || Highlighted || ShowsKeyboardFocus;
        }

        private TimeSpan Now => Context.MotionClock?.Invoke() ?? Stopwatch.GetElapsedTime(0);

        private void UpdatePull() {
            bool wanted = PullWanted();
            if (wanted != pullWanted) {
                pullWanted = wanted;
                pullFrom = pullOpacity;
                pullStart = Now;
            }
            float target = pullWanted ? 1 : 0;
            if (Motion.ReduceMotion)
                pullOpacity = target;
            else if (pullOpacity != target) {
                double progress = Math.Clamp((Now - pullStart) / Motion.HoverDuration, 0, 1);
                pullOpacity = (float)(pullFrom + ((target - pullFrom) * progress));
                if (progress < 1)
                    Context.MotionRequested?.Invoke();
                else
                    pullOpacity = target;
            }
            if (pullTab is null)
                return;
            pullTab.Opacity = pullOpacity;
            bool shown = SubElements.Contains(pullTab);
            bool keep = pullWanted || pullOpacity > 0;
            if (keep && !shown)
                SubElements.Add(pullTab);
            else if (!keep && shown)
                SubElements.Remove(pullTab);
        }

        private protected override void DrawCardWash(SKCanvas canvas, CanvasTokens tokens) {
            if (ShowsDropTarget)
                NodeCardPainter.DrawRoundedBox(canvas, CardGeometry().Rect, tokens.NodeRadius, tokens.AccentSoft, 0, tokens.AccentSoft);
        }

        private protected override void DrawTitleIcon(SKCanvas canvas, SKRect icon) {
            CanvasTokens tokens = Tokens;
            NodeCardPainter.DrawRoundedBox(canvas, icon, TitleGlyphRadius, tokens.WellBackground, NodeCardPainter.CardStrokeWidth, tokens.Border);
            float size = tokens.Glyph16;
            NodeCardPainter.DrawGlyph(canvas, TitleGlyphKey, SKRect.Create(icon.MidX - (size / 2), icon.MidY - (size / 2), size, size), tokens.Text);
        }

        public override void Paint(SKCanvas canvas, NodeDrawingStyle style) {
            base.Paint(canvas, style);
            if (Visible && Context.ArmedTab is { } armed && previews.ContainsValue(armed))
                armed.Paint(canvas, style);
        }

        protected override void TabClicked(ItemTabElement tab) {
            if (tab.IsPull && Domain is { } domain)
                Context.PullItemRequested?.Invoke(domain);
        }

        protected override void AddRClickMenuOptions(List<MenuEntry> entries, bool nodeInSelection, string? clipboardText) {
            entries.Add(MenuEntry.Divider);
            if (pullEligible && Domain is { } domain)
                entries.Add(MenuEntry.Item("Pull Item…", () => Context.PullItemRequested?.Invoke(domain)));
            if (Network is { } network)
                entries.Add(MenuEntry.Item("Show Network", () => Context.ShowNetworkRequested?.Invoke(network)));
        }

        private string? RefusalText() {
            if (Context.LinkDrag is not { } drag || IsDropTarget || Network is not { } network)
                return null;
            if (drag.Origin == LinkType.Output)
                return !ViewModel.CanTakeInput(drag.Item) && network.Kind == NetworkKind.Bots && drag.Item.Item is IFluid ? "Robots can’t carry fluids." : null;
            return ViewModel.CanGiveOutput(drag.Item) ? null : $"{network.Name} doesn’t carry {drag.Item.FriendlyName}.";
        }

        protected override List<TooltipInfo> GetMyToolTips(Point graphPoint, bool exclusive) {
            var tips = new List<TooltipInfo>();
            if (RefusalText() is { } refusal)
                tips.Add(new TooltipInfo(Context.Viewport.GraphToScreen(graphPoint), Direction.Up, refusal));
            Point centre = LocalToGraph(new Point(0, 0));
            if (detail.Tooltip is { } note && detailRect.Contains(graphPoint.X - centre.X, graphPoint.Y - centre.Y))
                tips.Add(new TooltipInfo(Context.Viewport.GraphToScreen(graphPoint), Direction.Up, note));
            if (tips.Count == 0)
                tips.AddRange(ExclusiveHelpTooltip($"Left click on this node to edit {NetworkName}.\nRight click for options.", exclusive));
            return tips;
        }

        public override void Dispose() {
            pullTab?.Dispose();
            foreach (ItemTabElement preview in previews.Values)
                preview.Dispose();
            previews.Clear();
            base.Dispose();
        }
    }
}
