using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.App.Canvas.Elements;
using Foreman.App.Views;
using Foreman.App.Views.Logistics;
using Foreman.App.Views.Research;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.App.Views.Networks;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace Foreman.App.ViewModels {
    public sealed class LinkSegmentViewModel : ObservableObject, IDisposable {
        private const int PickIconSize = 28;

        private readonly IProductionGraphSession session;
        private readonly Func<NodeId, string> nodeName;
        private readonly Dictionary<SKBitmap, Bitmap> iconCache = [];
        private bool suppressWrites;
        private bool disposed;
        private NodeLink domain;
        private int refreshCount;

        public LinkSegmentViewModel(IProductionGraphSession session, LinkId id, Func<NodeId, string>? nodeName = null) {
            this.session = session;
            Id = id;
            this.nodeName = nodeName ?? DefaultNodeName;
            if (!session.TryGetDomainLink(id, out NodeLink? link) || link is null)
                throw new InvalidOperationException("Link has no domain link.");
            domain = link;
            ShowLinkCommand = new RelayCommand(() => {
                if (PartnerLinkId is LinkId partner)
                    ShowLinkRequested?.Invoke(this, partner);
            });
            RevertKindCommand = new RelayCommand(() => Editor.SetLinkTransport(Id, null));
            RevertBeltCommand = new RelayCommand(() => Editor.SetLinkBelt(Id, null));
            RevertPumpCommand = new RelayCommand(() => Editor.SetLinkPump(Id, null));
            ShowNetworkCommand = new RelayCommand(() => {
                if (LinkedNetwork is { } network)
                    NetworkRequested?.Invoke(this, network);
            });
            session.Graph.LogisticsUpdated += OnLogisticsUpdated;
            Refresh();
        }

        public LinkId Id { get; }
        public event EventHandler<LinkId>? ShowLinkRequested;
        public event EventHandler? Refreshed;
        public event EventHandler<Network>? NetworkRequested;

        private IProductionGraphEditor Editor => session.Editor;
        private ProductionGraph Graph => session.Graph;

        public SKBitmap? ItemIcon => domain.Item.Item?.Icon;
        public string Title { get; private set; } = "";
        public string Subtitle { get; private set; } = "";
        public string AccessibleLabel { get; private set; } = "";
        public string RateText { get; private set; } = "";
        public bool RateIsShort { get; private set; }

        public Network? LinkedNetwork { get; private set; }
        public bool IsNetworkLink => LinkedNetwork is not null;
        public const string NetworkKindNote = "Set by the network node. Links into and out of a network node use its kind.";
        public string NetworkGroupTitle { get; private set; } = "";
        public string NetworkName { get; private set; } = "";
        public string? ShortText { get; private set; }
        public bool ShowsFigure { get; private set; }
        public string FigureLabel { get; private set; } = "";
        public string FigureText { get; private set; } = "";
        public string FigureNote { get; private set; } = "";
        public string FigureSpoken { get; private set; } = "";
        public ICommand ShowNetworkCommand { get; }

        public IReadOnlyList<TransportKind> Kinds { get; private set; } = [];
        public IReadOnlyList<string> KindItems { get; private set; } = [];
        public TransportKind SelectedKind { get; private set; }
        public int SelectedKindIndex {
            get => Kinds.ToList().IndexOf(SelectedKind);
            set {
                if (suppressWrites || value < 0 || value >= Kinds.Count)
                    return;
                SetKind(Kinds[value]);
            }
        }
        public string? KindNote { get; private set; }
        public string KindHelp { get; private set; } = "";
        public bool IsKindOverridden { get; private set; }

        public bool ShowsEntity { get; private set; }
        public string EntityLabel { get; private set; } = "";
        public IReadOnlyList<PickGridItem> BeltCells { get; private set; } = [];
        public IReadOnlyList<PickGridItem> PumpCells { get; private set; } = [];
        public IReadOnlyList<PickGridItem> EntityCells => SelectedKind == TransportKind.Pumped ? PumpCells : BeltCells;
        public PickGridItem? SelectedBelt { get; private set; }
        public PickGridItem? SelectedPump { get; private set; }
        public PickGridItem? SelectedEntity => SelectedKind == TransportKind.Pumped ? SelectedPump : SelectedBelt;
        public string EntityNote { get; private set; } = "";
        public string? EntityWarning { get; private set; }
        public bool IsEntityOverridden { get; private set; }
        public string EntityRevertName { get; private set; } = "";
        public string EntityRevertHelp { get; private set; } = "";
        public string EntityGroupName => SelectedKind == TransportKind.Pumped ? "Pump" : "Belt";

        public bool ShowsOptions { get; private set; }
        public bool Stacked {
            get => domain.Stacked;
            set {
                if (suppressWrites || domain.Stacked == value)
                    return;
                Edit(() => Editor.SetLinkStacked(Id, value));
            }
        }
        public bool OwnBelt {
            get => domain.OwnBelt;
            set {
                if (suppressWrites || domain.OwnBelt == value)
                    return;
                Edit(() => Editor.SetLinkOwnBelt(Id, value));
            }
        }
        public string StackedNote { get; private set; } = "";
        public bool StackedNoteIsWarning { get; private set; }

        public bool ShowsCountGroup { get; private set; }
        public string CountGroupTitle { get; private set; } = "";
        public bool ShowsMode { get; private set; }
        public string ModeName { get; private set; } = "";
        public int ModeIndex {
            get => IsFixed ? 1 : 0;
            set {
                if (suppressWrites)
                    return;
                if (value == 1 && !IsFixed)
                    SetFixed(Math.Max(1, AutoCount));
                else if (value == 0 && IsFixed) {
                    Edit(() => Editor.SetLinkFixedCount(Id, null));
                }
            }
        }
        public bool IsFixed => SelectedKind switch {
            TransportKind.Belt => domain.FixedLanes is not null,
            TransportKind.Pumped => domain.FixedPumps is not null,
            _ => false,
        };
        public string CountLabel => SelectedKind == TransportKind.Pumped ? "Pumps" : "Lanes";
        public int CountMaximum => SelectedKind == TransportKind.Pumped ? 99 : 999;
        public int FixedCount {
            get => (SelectedKind == TransportKind.Pumped ? domain.FixedPumps : domain.FixedLanes) ?? 1;
            set {
                if (suppressWrites || !IsFixed)
                    return;
                int clamped = Math.Clamp(value, 1, CountMaximum);
                if (clamped == FixedCount)
                    return;
                Edit(() => Editor.SetLinkFixedCount(Id, clamped));
            }
        }
        public string? FixedNote { get; private set; }
        public string FixedValueSpoken => SelectedKind == TransportKind.Pumped ? LogisticsText.Pumps(FixedCount) : LogisticsText.Lanes(FixedCount);

        public bool ShowsNeeds { get; private set; }
        public string NeedsText { get; private set; } = "";
        public string? NeedsNote { get; private set; }
        public string NeedsSpoken { get; private set; } = "";
        public bool NeedsIsError { get; private set; }
        public bool NeedsIsStale { get; private set; }
        public string? ErrorText { get; private set; }
        public string? WarningText { get; private set; }
        public string? NoCountNote { get; private set; }
        public LinkId? PartnerLinkId { get; private set; }
        public string? PartnerName { get; private set; }
        public const string ShowLinkHelp = "Selects the link that shares this belt.";

        public bool ShowsNoData { get; private set; }
        public string NoDataHeadline { get; private set; } = "";
        public string NoDataSentence { get; private set; } = "";

        public ICommand ShowLinkCommand { get; }
        public ICommand RevertKindCommand { get; }
        public ICommand RevertBeltCommand { get; }
        public ICommand RevertPumpCommand { get; }

        private int AutoCount => Graph.Logistics.For(domain) is { } count ? (SelectedKind == TransportKind.Pumped ? count.Pumps : count.Lanes) : 0;

        public void PickBelt(PickGridItem item) {
            if (item.Key is not IBelt belt)
                return;
            Edit(() => Editor.SetLinkBelt(Id, belt == Graph.DefaultBelt ? null : belt.Name));
        }

        public void PickPump(PickGridItem item) {
            if (item.Key is not IPump pump)
                return;
            Edit(() => Editor.SetLinkPump(Id, pump == Graph.DefaultPump ? null : pump.Name));
        }

        private void SetKind(TransportKind kind) {
            Edit(() => Editor.SetLinkTransport(Id, kind == DefaultKind ? null : kind));
        }

        private void SetFixed(int count) {
            Edit(() => Editor.SetLinkFixedCount(Id, Math.Clamp(count, 1, CountMaximum)));
        }

        private TransportKind DefaultKind => domain.Item.Item is IFluid ? Graph.DefaultFluidTransport : TransportKind.Belt;

        private void OnLogisticsUpdated(object? sender, EventArgs e) {
            if (!disposed)
                Refresh();
        }

        public void Dispose() {
            disposed = true;
            session.Graph.LogisticsUpdated -= OnLogisticsUpdated;
            foreach (Bitmap bitmap in iconCache.Values)
                bitmap.Dispose();
            iconCache.Clear();
        }

        private void Edit(Action edit) {
            int before = refreshCount;
            edit();
            if (refreshCount == before)
                Refresh();
        }

        public void Refresh() {
            if (disposed)
                return;
            refreshCount++;
            suppressWrites = true;
            try {
                if (session.TryGetDomainLink(Id, out NodeLink? current) && current is not null)
                    domain = current;
                Build();
            } finally {
                suppressWrites = false;
            }
            OnPropertyChanged(string.Empty);
            Refreshed?.Invoke(this, EventArgs.Empty);
        }

        private void Build() {
            ProductionGraph.RateUnit unit = Graph.SelectedRateUnit;
            ItemQualityPair item = domain.Item;
            string itemName = ItemName(item);
            session.View.TryGetLink(Id, out INodeLinkViewModel? linkView);
            string supplier = linkView is null ? "" : nodeName(linkView.SupplierId), consumer = linkView is null ? "" : nodeName(linkView.ConsumerId);
            Title = itemName;
            Subtitle = $"Link · {supplier} → {consumer}";
            AccessibleLabel = $"{itemName}, link from {supplier} to {consumer}";
            RateText = LogisticsText.Rate(domain.ThroughputPerSec, unit);
            BuildNetwork(itemName, unit);

            Kinds = TransportKinds.AllowedFor(item);
            KindItems = [.. Kinds.Select(KindName)];
            SelectedKind = domain.EffectiveTransport;
            TransportKind defaultKind = DefaultKind;
            IsKindOverridden = domain.Transport is TransportKind overridden && overridden != defaultKind;
            KindNote = IsNetworkLink ? NetworkKindNote : IsKindOverridden ? "Graph default: " + KindName(defaultKind) : null;
            KindHelp = "Graph default: " + KindName(defaultKind) + ".";

            DataCache? cache = item.Item?.Owner;
            bool hasData = cache?.HasLogisticsData ?? true;
            LinkCount? count = Graph.Logistics.For(domain);
            bool isBelt = SelectedKind == TransportKind.Belt, isPumped = SelectedKind == TransportKind.Pumped;
            bool hasUnits = isBelt || isPumped;

            ShowsNoData = hasUnits && !hasData;
            NoDataHeadline = ShowsNoData ? $"No {(isBelt ? "belt" : "pump")} data in this preset" : "";
            NoDataSentence = ShowsNoData
                ? $"“{cache?.PresetName}” was made by an older version of Foreman. Update it from Factorio in Settings > Presets to count {(isBelt ? "belts" : "pumps")}."
                : "";

            BuildEntity(cache, unit, isBelt, isPumped, hasData);
            BuildOptions(isBelt && hasData, unit);

            ShowsCountGroup = (hasUnits && hasData) || SelectedKind == TransportKind.Pipeline;
            CountGroupTitle = SelectedKind switch { TransportKind.Belt => "Belts", TransportKind.Pumped => "Pumps", _ => "Pipeline" };
            ShowsMode = hasUnits && hasData;
            ModeName = isPumped ? "Pump count" : "Belt count";
            NoCountNote = !IsNetworkLink && SelectedKind is TransportKind.Train or TransportKind.Bots ? NetworkText.OrdinaryLinkNote(SelectedKind) : null;
            BuildCount(count, unit, isBelt, isPumped);
        }

        private void BuildNetwork(string itemName, ProductionGraph.RateUnit unit) {
            LinkedNetwork = domain.NetworkEnd?.Network;
            RateIsShort = false;
            ShortText = null;
            ShowsFigure = false;
            if (LinkedNetwork is not { } network)
                return;
            bool trains = network.Kind == NetworkKind.Train;
            NetworkGroupTitle = trains ? "Train" : "Bots";
            NetworkName = network.Name;
            NetworkLinkCount? count = Graph.NetworkCounts.For(domain);
            if (count is { ShortPerSec: > 0 }) {
                double wanted = domain.ThroughputPerSec + count.ShortPerSec;
                RateText = $"{NodeCardPainter.Number(domain.ThroughputPerSec * ProductionGraph.RateMultiplierFor(unit))} of {LogisticsText.Rate(wanted, unit)}";
                RateIsShort = true;
                ShortText = NetworkText.Shortage(Graph, Graph.NetworkCounts, network, domain.Item, unit);
            }
            if (trains && Graph.NetworkFigures.HasData && count is not null) {
                ShowsFigure = true;
                FigureLabel = "Loads";
                FigureText = NetworkText.LoadsRate(count.LoadsPerMinute);
                FigureNote = $"Wagon loads of {itemName} on this link.";
                FigureSpoken = $"Loads, {NetworkText.SpokenLoadsRate(count.LoadsPerMinute)}";
            } else if (!trains && count?.RobotsShare is int share && Graph.NetworkCounts.For(network)?.Robots is int robots) {
                ShowsFigure = true;
                FigureLabel = "Robots";
                FigureText = $"about {share} of {robots}";
                FigureNote = $"This link’s share of {network.Name}.";
                FigureSpoken = $"Robots, about {share} of {robots}";
            }
        }

        private void BuildEntity(DataCache? cache, ProductionGraph.RateUnit unit, bool isBelt, bool isPumped, bool hasData) {
            ShowsEntity = (isBelt || isPumped) && hasData;
            EntityLabel = isPumped ? "Pump" : "Belt";
            IBelt? belt = domain.EffectiveBelt;
            IPump? pump = domain.EffectivePump;
            BeltCells = [.. LogisticsMath.BySpeed(cache?.Belts.Values ?? []).Select(b => Item(b, b.Icon, b == belt, $"{NodeCardPainter.Number(b.ItemsPerSecond)} items per second"))];
            PumpCells = [.. LogisticsMath.BySpeed(cache?.Pumps.Values ?? []).Select(p => Item(p, p.Icon, p == pump, $"{NodeCardPainter.Number(p.UnitsPerSecond)} units per second"))];
            SelectedBelt = BeltCells.FirstOrDefault(c => c.IsSelected);
            SelectedPump = PumpCells.FirstOrDefault(c => c.IsSelected);

            if (isPumped) {
                IsEntityOverridden = domain.Pump is not null && domain.Pump != Graph.DefaultPump;
                EntityNote = pump is null ? "" : $"{pump.FriendlyName} · {LogisticsText.Rate(pump.UnitsPerSecond, unit)}";
                EntityWarning = PumpCells.Count == 0 ? "No pump in this preset." : null;
                if (IsEntityOverridden && Graph.DefaultPump is { } defaultPump)
                    EntityNote += "\nGraph default: " + defaultPump.FriendlyName;
                EntityRevertName = "Use graph default pump";
                EntityRevertHelp = "Sets it back to " + (Graph.DefaultPump?.FriendlyName ?? "the graph default") + ".";
            } else {
                IsEntityOverridden = domain.Belt is not null && domain.Belt != Graph.DefaultBelt;
                EntityNote = belt is null ? "" : $"{belt.FriendlyName} · {LogisticsText.Rate(belt.ItemsPerSecond, unit)}";
                EntityWarning = BeltCells.Count == 0 ? "No belt in this preset." : null;
                if (IsEntityOverridden && Graph.DefaultBelt is { } defaultBelt)
                    EntityNote += "\nGraph default: " + defaultBelt.FriendlyName;
                EntityRevertName = "Use graph default belt";
                EntityRevertHelp = "Sets it back to " + (Graph.DefaultBelt?.FriendlyName ?? "the graph default") + ".";
            }
        }

        private void BuildOptions(bool shows, ProductionGraph.RateUnit unit) {
            ShowsOptions = shows;
            double bonus = Graph.Research.BeltStackBonus ?? 0;
            StackedNoteIsWarning = bonus <= 0;
            if (bonus <= 0) {
                StackedNote = "Belt stacking isn’t researched in this graph, so counts treat this belt as unstacked.";
                return;
            }
            double each = domain.EffectiveBelt is { } belt ? LogisticsMath.BeltCapacity(belt, true, Graph.Research).Capacity : 0;
            StackedNote = $"Belt stack size is +{NodeCardPainter.Number(bonus)}, so each belt carries {LogisticsText.Rate(each, unit)}.";
        }

        private void BuildCount(LinkCount? count, ProductionGraph.RateUnit unit, bool isBelt, bool isPumped) {
            ErrorText = null;
            WarningText = null;
            NeedsNote = null;
            NeedsIsError = false;
            NeedsIsStale = false;
            PartnerLinkId = null;
            PartnerName = null;
            FixedNote = null;
            ShowsNeeds = ShowsCountGroup;
            if (!ShowsNeeds || count is null) {
                NeedsText = ShowsNeeds ? LogisticsText.Unsolved : "";
                NeedsNote = ShowsNeeds ? "Counts show once a solve works." : null;
                NeedsSpoken = $"Needs, {NeedsText}. {NeedsNote}";
                return;
            }

            if (IsFixed) {
                int n = FixedCount;
                if (isPumped) {
                    double moves = n * (domain.EffectivePump?.UnitsPerSecond ?? 0);
                    FixedNote = $"{LogisticsText.Pumps(n)} {(n == 1 ? "moves" : "move")} {LogisticsText.Rate(moves, unit)}.";
                } else
                    FixedNote = $"{LogisticsText.Lanes(n)} {(n == 1 ? "makes" : "make")} {LogisticsText.Belts(n)}.";
            }

            if (count.NeverSolved) {
                NeedsText = LogisticsText.Unsolved;
                NeedsNote = "Counts show once a solve works.";
                NeedsSpoken = $"Needs, no count yet. {NeedsNote}";
                return;
            }

            string needed = LogisticsText.Rate(count.RatePerSec, unit);
            switch (count.Kind) {
                case TransportKind.Belt:
                    NeedsText = LogisticsText.Belts(count.Lanes);
                    if (count.SharesWith is { } shared) {
                        NeedsText += ", shared with " + shared.Item.Item?.FriendlyName;
                        PartnerName = shared.Item.Item?.FriendlyName;
                        PartnerLinkId = session.View.Links.Select(l => (LinkId?)l.Id).FirstOrDefault(id => session.TryGetDomainLink(id!.Value, out NodeLink? l2) && ReferenceEquals(l2, shared));
                    } else if (domain.OwnBelt && count.Lanes % 2 == 1)
                        NeedsText += ", own belt";
                    NeedsNote = count.Belt is null ? null : $"{needed} needed. Each {(count.StackApplied ? "stacked " : "")}{count.Belt.FriendlyName} carries {LogisticsText.Rate(count.CapacityPerSec, unit)}.";
                    break;
                case TransportKind.Pumped:
                    NeedsText = LogisticsText.Pumps(count.Pumps);
                    NeedsNote = count.Pump is null ? null : $"{needed} needed. Each {count.Pump.FriendlyName} moves {LogisticsText.Rate(count.Pump.UnitsPerSecond, unit)}.";
                    break;
                case TransportKind.Pipeline:
                    NeedsText = "1 pipeline";
                    NeedsNote = $"{needed} needed. A pipeline moves up to {LogisticsText.Rate(LogisticsMath.PipelineLimitPerSec, unit)}.";
                    if (count.PipeLimitExceeded)
                        WarningText = $"This link carries {needed}. A pipeline moves up to {LogisticsText.Rate(LogisticsMath.PipelineLimitPerSec, unit)}, so use pumps or split the line.";
                    break;
            }

            if (LogisticsText.IsOver(count)) {
                ErrorText = LogisticsText.OverSentence(count, unit) + (isPumped ? " Raise the pumps or set them to Auto." : " Raise the lanes or set them to Auto.");
                NeedsIsError = true;
                NeedsNote = LogisticsText.OverText(count) + ".";
            } else if (count.Stale) {
                NeedsIsStale = true;
                NeedsNote = "These counts are from the last solve that worked.";
            }

            NeedsSpoken = !NeedsIsError && !NeedsIsStale
                ? $"Needs, {NeedsText}. {NeedsRateSpoken(count.RatePerSec, unit)} needed."
                : $"Needs, {NeedsText}. {NeedsNote}";
        }

        private static string NeedsRateSpoken(double perSec, ProductionGraph.RateUnit unit) =>
            $"{NodeCardPainter.Number(perSec * ProductionGraph.RateMultiplierFor(unit))} per {NodeCardPainter.UnitWord(unit)}";

        private PickGridItem Item(IDataObjectBase data, SKBitmap? icon, bool selected, string subtitle) =>
            new(data, data.FriendlyName, subtitle, icon is null ? null : (IImage)IconBaker.GetOrBake(iconCache, icon, PickIconSize), selected, data.Available, false);

        private static string KindName(TransportKind kind) => kind.ToString();

        private static string ItemName(ItemQualityPair item) {
            string name = item.Item?.FriendlyName ?? "";
            return item.Quality is { PrevQuality: not null } quality ? $"{name} ({quality.FriendlyName})" : name;
        }

        private string DefaultNodeName(NodeId id) =>
            session.View.TryGetNode(id, out INodeViewModel? node) && node is not null ? node switch {
                IRecipeNodeViewModel recipe => recipe.BaseRecipe.FriendlyName ?? "",
                ISupplierNodeViewModel supplier => supplier.SuppliedItem.FriendlyName ?? "",
                IConsumerNodeViewModel consumer => consumer.ConsumedItem.FriendlyName ?? "",
                IPassthroughNodeViewModel passthrough => passthrough.PassthroughItem.FriendlyName ?? "",
                _ => "",
            } : "";
    }
}
