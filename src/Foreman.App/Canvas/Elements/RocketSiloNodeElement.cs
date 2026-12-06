using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.App.Canvas.KitSkia;
using Foreman.App.Views.Networks;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Foreman.App.Canvas.Elements {
    public sealed class RocketSiloNodeElement : RecipeNodeElement {
        private const float GroupGap = 16, TitleGlyphRadius = 5;
        private const string LaunchCapNote = "Nothing flows out of a silo with cargo.";

        private ItemTabElement? launchCap;
        private NodeText? rocketsText;

        public RocketSiloNodeElement(NodeElementContext context, IRocketSiloNodeViewModel viewModel) : base(context, viewModel) {
        }

        private IRocketSiloNodeViewModel SiloViewModel => (IRocketSiloNodeViewModel)ViewModel;
        private RocketSiloNode? Domain => Context.DomainNodeLookup?.Invoke(ViewModel.Id) as RocketSiloNode;
        private SiloCount? Count => Domain is { HasCargo: true } domain ? Context.Networks.For(domain) : null;
        private bool HasCargo => SiloViewModel.HasCargo;
        private bool OverConstrained => Count is { IsOverConstrained: true };
        private double RocketsPerMinute => (Domain?.RocketsPerSecond ?? 0) * 60;

        internal ItemTabElement? LaunchCap => launchCap is not null && SubElements.Contains(launchCap) ? launchCap : null;
        internal IReadOnlyList<ItemTabElement> CargoTabs => HasCargo ? [.. InputTabs.Where(IsCargo)] : [];
        internal IReadOnlyList<ItemTabElement> PartTabs => [.. InputTabs.Where(tab => !IsCargo(tab))];
        internal NodeText? RocketsText => rocketsText;

        internal string LaunchCapTooltip => $"Launches {NetworkText.Rockets(RocketsPerMinute)}. {LaunchCapNote}";
        internal string LaunchCapSpoken => $"Launches {NetworkText.SpokenRockets(RocketsPerMinute)}. {LaunchCapNote}";

        internal override IReadOnlyList<ItemTabElement> ItemTabs => LaunchCap is { } cap ? [.. OutputTabs, cap, .. InputTabs] : base.ItemTabs;

        private bool IsCargo(ItemTabElement tab) => tab.LinkType == LinkType.Input && SiloViewModel.CargoItems.Contains(tab.Item);

        internal int? PerRocket(ItemQualityPair item) =>
            HasCargo && SiloViewModel.CargoItems.Contains(item) && Domain?.ItemsPerRocket(item) is int perRocket and > 0 ? perRocket : null;

        internal string? CargoTooltip(ItemTabElement tab, double rate) {
            if (PerRocket(tab.Item) is not int perRocket)
                return null;
            string text = $"Cargo: {tab.Item.FriendlyName ?? ""}, {NodeCardPainter.Rate(rate, Context.RateUnit)} in";
            if (tab.Item.Item is IItem item && Domain?.MyGraph.NetworkFigures.RocketLiftWeight is double lift)
                text += $"\n{perRocket} per rocket ({NetworkText.Weight(item.Weight)} each, {NetworkText.Weight(lift)} lift)";
            return text;
        }

        private SKBitmap? SiloIcon => RecipeViewModel.SelectedAssembler.Icon is { } icon && !ReferenceEquals(icon, DataCache.UnknownIcon) ? icon : null;

        protected override string DisplayName => HasCargo ? "Rocket launch" : base.DisplayName;
        protected override SKBitmap? TitleIcon => HasCargo ? SiloIcon : base.TitleIcon;
        protected override SKBitmap? NodeIcon() => HasCargo ? SiloIcon ?? base.NodeIcon() : base.NodeIcon();

        protected override string FixedChipText => HasCargo ? "Fixed " + NodeCardPainter.Number(FixedSilos) : base.FixedChipText;

        private double FixedSilos => Count?.FixedSilos is int fixedSilos ? fixedSilos : ViewModel.DesiredSetValue;

        protected override bool ShowsShortBadge => OverConstrained || base.ShowsShortBadge;

        protected override bool InputTabShort(ItemQualityPair item, bool nodeShort) {
            if (!HasCargo || !SiloViewModel.CargoItems.Contains(item))
                return nodeShort;
            return OverConstrained || Count?.Cargo.FirstOrDefault(c => c.Item == item)?.IsShort == true;
        }

        protected override int InserterSignature => HashCode.Combine(base.InserterSignature, HasCargo, OverConstrained, RocketsLabel());

        private string RocketsLabel() => !HasCargo ? "" : SolveState == NodeSolveState.NeverSolved ? "—" : NetworkText.Rockets(RocketsPerMinute);

        private (List<ItemTabElement> Parts, List<ItemTabElement> Cargo) Groups() {
            List<ItemTabElement> cargo = [.. InputTabs.Where(IsCargo)];
            return ([.. InputTabs.Where(tab => !cargo.Contains(tab))], cargo);
        }

        private static float GroupGapScaled(CanvasTokens tokens) => GroupGap * (float)tokens.Scale;

        protected override int ComputeWidth() {
            if (!HasCargo)
                return base.ComputeWidth();
            CanvasTokens tokens = TokenBridge.Current;
            (List<ItemTabElement> parts, List<ItemTabElement> cargo) = Groups();
            int tabs = WidthForTabs(TabSpan(parts) + TabSpan(cargo) + (parts.Count > 0 && cargo.Count > 0 ? GroupGapScaled(tokens) : 0));
            if (Context.LevelOfDetail == LevelOfDetail.Low)
                return tabs;
            return Math.Max(tabs, WidthForSubRow(NodeCardPainter.Measure(RocketsLabel(), tokens.CanvasFontSize, tokens.CanvasEmphasizedWeight)));
        }

        protected override void AfterTabsPlaced(bool outputsOnTop) {
            CanvasTokens tokens = TokenBridge.Current;
            if (HasCargo)
                PlaceInputGroups(tokens);
            SyncLaunchCap(outputsOnTop, tokens);
        }

        private void PlaceInputGroups(CanvasTokens tokens) {
            (List<ItemTabElement> parts, List<ItemTabElement> cargo) = Groups();
            if (cargo.Count == 0)
                return;
            InputTabs = [.. parts, .. cargo];
            float gap = tokens.Space15, group = GroupGapScaled(tokens);
            float x = -(TabSpan(parts) + TabSpan(cargo) + (parts.Count > 0 ? group : 0)) / 2;
            int centreY = InputTabs[0].Location.Y;
            foreach (ItemTabElement tab in InputTabs) {
                tab.Location = new Point((int)Math.Round(x + (tab.Width / 2f)), centreY);
                x += tab.Width + (ReferenceEquals(tab, parts.LastOrDefault()) ? group : gap);
            }
        }

        private void SyncLaunchCap(bool outputsOnTop, CanvasTokens tokens) {
            if (!HasCargo) {
                launchCap?.Dispose();
                launchCap = null;
                return;
            }
            launchCap ??= new ItemTabElement(default, LinkType.Output, Context, this, TabVariant.LaunchCap);
            if (!SubElements.Contains(launchCap))
                SubElements.Add(launchCap);
            float y = outputsOnTop ? Top - tokens.NodeTabOverhang + (tokens.NodeTabHeight / 2) : -Top + tokens.NodeTabOverhang - (tokens.NodeTabHeight / 2);
            launchCap.Location = new Point(0, (int)Math.Round(y));
        }

        private protected override void LayoutDetail(CanvasTokens tokens, List<NodeText> detail) {
            base.LayoutDetail(tokens, detail);
            rocketsText = null;
            if (!HasCargo || Context.LevelOfDetail == LevelOfDetail.Low)
                return;
            string text = RocketsLabel();
            int weight = tokens.CanvasEmphasizedWeight;
            float width = NodeCardPainter.Measure(text, tokens.CanvasFontSize, weight);
            float rowTop = Top + NodeCardPainter.StatusRowTop(tokens);
            float right = Right - tokens.NodeInsetSide;
            rocketsText = ValueText(NodeTextRole.Rockets, text, new SKRect(right - width, rowTop, right, rowTop + tokens.NodeBadgeHeight), tokens.CanvasFontSize, weight, tokens.TextSecondary);
            detail.Add(rocketsText.Value);
        }

        private protected override void DrawTitleIcon(SKCanvas canvas, SKRect icon) {
            if (!HasCargo || SiloIcon is not null) {
                base.DrawTitleIcon(canvas, icon);
                return;
            }
            CanvasTokens tokens = Tokens;
            NodeCardPainter.DrawRoundedBox(canvas, icon, TitleGlyphRadius, tokens.WellBackground, NodeCardPainter.CardStrokeWidth, tokens.Border);
            float size = tokens.Glyph16;
            NodeCardPainter.DrawGlyph(canvas, "Kit.Glyph.Rocket", SKRect.Create(icon.MidX - (size / 2), icon.MidY - (size / 2), size, size), tokens.Text);
        }

        private bool OnLaunchCap(Point graphPoint) => LaunchCap is { } cap && cap.TabGeometry().Rect.Contains(graphPoint.X, graphPoint.Y);

        public override bool ContainsPoint(Point graphPoint) => base.ContainsPoint(graphPoint) || (Visible && OnLaunchCap(graphPoint));

        protected override List<TooltipInfo> GetMyToolTips(Point graphPoint, bool exclusive) {
            if (!OnLaunchCap(graphPoint))
                return base.GetMyToolTips(graphPoint, exclusive);
            ItemTabElement cap = LaunchCap!;
            Direction direction = ViewModel.NodeDirection == NodeDirection.Down ? Direction.Up : Direction.Down;
            return [new TooltipInfo(Context.Viewport.GraphToScreen(cap.GetConnectionPoint()), direction, LaunchCapTooltip)];
        }

        internal override string AutomationName {
            get {
                if (!HasCargo)
                    return base.AutomationName;
                var parts = new List<string> { DisplayName };
                if (SolveState == NodeSolveState.NeverSolved)
                    parts.Add("not yet solved");
                else {
                    string silos = NodeCardPainter.Count(ViewModel.ActualSetValue, Context.RoundAssemblerCount);
                    string building = RecipeViewModel.SelectedAssembler.FriendlyName ?? "";
                    parts.Add($"{silos} {building}{(silos == "1" ? "" : "s")}");
                    parts.Add(NetworkText.SpokenRockets(RocketsPerMinute));
                }
                parts.Add("cargo " + NetworkText.ItemList(CargoTabs.Select(tab => tab.Item.FriendlyName ?? "")));
                if (ViewModel.RateType == RateType.Manual)
                    parts.Add("fixed " + NodeCardPainter.Number(FixedSilos));
                if (OverConstrained)
                    parts.Add("short");
                if (ViewModel.KeyNode)
                    parts.Add("key node " + ViewModel.KeyNodeTitle);
                parts.AddRange(StateWords());
                return string.Join(", ", parts);
            }
        }
    }
}
