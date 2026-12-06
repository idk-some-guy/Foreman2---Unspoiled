using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.Input;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Mac.Canvas;
using Foreman.Mac.Canvas.Elements;
using Foreman.Mac.Views;
using Foreman.Mac.Views.Logistics;
using Foreman.Mac.Views.Research;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Nodes;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace Foreman.Mac.ViewModels {
    public sealed class InputInserterViewModel {
        private const int PickIconSize = 28, HeadingIconSize = 16, MaxInserters = 99;
        public const string LimitedLabel = "Inserter-limited.";

        private readonly GraphViewer viewer;
        private readonly NodeId nodeId;
        private readonly DataCache cache;
        private readonly Dictionary<SKBitmap, Bitmap> iconCache;
        private bool suppressWrites;
        private RecipeNode? domain;

        internal InputInserterViewModel(GraphViewer viewer, NodeId nodeId, ItemQualityPair item, DataCache cache, Dictionary<SKBitmap, Bitmap> iconCache) {
            this.viewer = viewer;
            this.nodeId = nodeId;
            this.cache = cache;
            this.iconCache = iconCache;
            Item = item;
            RevertCommand = new RelayCommand(() => {
                Editor.SetInputInserter(nodeId, Item, null);
                Refresh();
            });
            Refresh();
        }

        public ItemQualityPair Item { get; }
        public event EventHandler? Refreshed;

        private IProductionGraphEditor Editor => viewer.Session.Editor;
        private ProductionGraph Graph => viewer.Session.Graph;

        public string ItemName { get; private set; } = "";
        public IImage? ItemIcon { get; private set; }
        public string RateText { get; private set; } = "";

        public IReadOnlyList<PickGridItem> InserterCells { get; private set; } = [];
        public PickGridItem? SelectedInserter { get; private set; }
        public bool IsOverridden { get; private set; }
        public string InserterNote { get; private set; } = "";
        public string? InserterWarning { get; private set; }
        public string RevertName { get; private set; } = "";
        public string RevertHelp { get; private set; } = "";
        public ICommand RevertCommand { get; }

        public bool ShowsNoData { get; private set; }
        public string NoDataHeadline { get; private set; } = "";
        public string NoDataSentence { get; private set; } = "";

        public bool ShowsCount { get; private set; }
        public int ModeIndex {
            get => IsFixed ? 1 : 0;
            set {
                if (suppressWrites)
                    return;
                if (value == 1 && !IsFixed)
                    SetFixed(Math.Max(1, AutoCount));
                else if (value == 0 && IsFixed) {
                    Editor.SetInputFixedInserters(nodeId, Item, null);
                    Refresh();
                }
            }
        }
        public bool IsFixed => domain?.GetInputLogistics(Item).FixedInserters is not null;
        public int FixedCount {
            get => domain?.GetInputLogistics(Item).FixedInserters ?? 1;
            set {
                if (suppressWrites || !IsFixed)
                    return;
                int clamped = Math.Clamp(value, 1, MaxInserters);
                if (clamped == FixedCount)
                    return;
                SetFixed(clamped);
            }
        }
        public static int CountMaximum => MaxInserters;
        public string ModeName => "Inserters per machine for " + ItemName;
        public string GridName => "Inserter for " + ItemName;
        public string GroupName => "Inserters for " + ItemName;
        public string? CountNote { get; private set; }
        public string? LimitedSentence { get; private set; }
        public string? LimitedLine => LimitedSentence is null ? null : LimitedLabel + " " + LimitedSentence;
        public string? ShortText { get; private set; }
        public string SpokenHelp { get; private set; } = "";

        private int AutoCount => count?.PerMachine ?? 0;
        private InputInserterCount? count;

        public void PickInserter(PickGridItem item) {
            if (item.Key is not IInserter inserter)
                return;
            Editor.SetInputInserter(nodeId, Item, inserter == Graph.DefaultInserter ? null : inserter.Name);
            Refresh();
        }

        private void SetFixed(int value) {
            Editor.SetInputFixedInserters(nodeId, Item, Math.Clamp(value, 1, MaxInserters));
            Refresh();
        }

        public void Refresh() {
            suppressWrites = true;
            try {
                if (viewer.Session.TryGetDomainNode(nodeId, out BaseNode? node) && node is RecipeNode recipe)
                    domain = recipe;
                Build();
            } finally {
                suppressWrites = false;
            }
            Refreshed?.Invoke(this, EventArgs.Empty);
        }

        private void Build() {
            RecipeNode? node = domain;
            ProductionGraph.RateUnit unit = Graph.SelectedRateUnit;
            ItemName = NameOf(Item);
            ItemIcon = Item.Icon is null ? null : IconBaker.GetOrBake(iconCache, Item.Icon, HeadingIconSize);
            count = node is null ? null : Graph.Logistics.For(node, Item);
            RateText = node is null || node.SolveState == NodeSolveState.NeverSolved
                ? LogisticsText.Unsolved + " in"
                : LogisticsText.Rate(node.inputRateFor(Item) * node.ActualRatePerSec, unit) + " in";

            bool hasData = cache.HasLogisticsData;
            ShowsNoData = !hasData;
            NoDataHeadline = ShowsNoData ? "No inserter data in this preset" : "";
            NoDataSentence = ShowsNoData
                ? $"“{cache.PresetName}” was made by an older version of Foreman. Update it from Factorio in Settings > Presets to count inserters."
                : "";

            IInserter? effective = node?.EffectiveInserter(Item);
            bool stacked = node?.StackedFeed(Item) ?? false;
            InserterCells = [.. LogisticsMath.BySpeed(cache.Inserters.Values).Select(i =>
                Cell(i, i == effective, $"{NodeCardPainter.Number(LogisticsMath.InserterRate(i, Graph.Research, stacked))} items per second"))];
            SelectedInserter = InserterCells.FirstOrDefault(c => c.IsSelected);
            IInserter? defaultInserter = Graph.DefaultInserter;
            InserterWarning = InserterCells.Count == 0 ? "No inserter in this preset." : null;
            IsOverridden = node?.GetInputLogistics(Item).Inserter is { } chosen && chosen != defaultInserter;
            InserterNote = effective is null ? "" : $"{effective.FriendlyName} · {LogisticsText.Rate(LogisticsMath.InserterRate(effective, Graph.Research, stacked), unit)} each";
            if (IsOverridden && defaultInserter is not null)
                InserterNote += "\nGraph default: " + defaultInserter.FriendlyName;
            RevertName = "Use graph default inserter";
            RevertHelp = "Sets it back to " + (defaultInserter?.FriendlyName ?? "the graph default") + ".";

            BuildCount(node, unit);
        }

        private void BuildCount(RecipeNode? node, ProductionGraph.RateUnit unit) {
            CountNote = null;
            LimitedSentence = null;
            ShortText = null;
            ShowsCount = cache.HasLogisticsData && count?.Inserter is not null;
            SpokenHelp = "";
            if (!ShowsCount || node is null || count is not { } c || node.SolveState == NodeSolveState.NeverSolved)
                return;

            CountNote = $"{c.PerMachine.ToString(DisplayCulture.Format)} per machine, {c.Total.ToString(DisplayCulture.Format)} in total.";
            if (c.HandCappedByBelt)
                CountNote += $" The stacked belt limits each swing to {c.Hand.ToString(DisplayCulture.Format)}.";

            if (c.Fixed is int fixedCount) {
                string carry = $"{ResearchText.CountWords(fixedCount, true)} {(fixedCount == 1 ? "inserter carries" : "inserters carry")} {LogisticsText.Rate(fixedCount * c.InserterRate, unit)} per machine";
                double craftingRate = node.CraftingFactoryRate();
                string needs = LogisticsText.Rate(craftingRate > 0 ? node.inputRateFor(Item) / craftingRate : 0, unit);
                if (c.IsShort)
                    ShortText = $"{carry}, but this node’s fixed buildings need {needs}. Add inserters, or set either to Auto.";
                else if (c.IsLimited)
                    LimitedSentence = $"{carry}, below the {needs} this input needs, so the node needs {NodeCardPainter.Number(c.Buildings)} buildings instead of {NodeCardPainter.Number(c.BuildingsWithoutCap)}.";
            }
            SpokenHelp = (LimitedLine is null ? "" : LimitedLine + " ") + CountNote;
        }

        private PickGridItem Cell(IInserter inserter, bool selected, string subtitle) =>
            new(inserter, inserter.FriendlyName, subtitle, inserter.Icon is null ? null : IconBaker.GetOrBake(iconCache, inserter.Icon, PickIconSize), selected, inserter.Available, false);

        private static string NameOf(ItemQualityPair item) {
            string name = item.Item?.FriendlyName ?? "";
            return item.Quality is { PrevQuality: not null } quality ? $"{name} ({quality.FriendlyName})" : name;
        }
    }
}
