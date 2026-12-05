using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Mac.Canvas.Elements;
using Foreman.Mac.Views;
using Foreman.Mac.Views.Logistics;
using Foreman.Mac.Views.Networks;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.Mac.ViewModels {
    public sealed record NetworkItemRow(SKBitmap? Icon, string Name, string Trailing, bool TrailingIsError, string Spoken, bool ShowsFigures,
        string LoadsText, string LoadsSpoken, string StationsText, string? FillNote, string StationsSpoken);

    public sealed class NetworkNodeSegmentViewModel : ObservableObject, IDisposable {
        public const int PerWagonMaximum = 12;
        public const int PumpsPerWagonMaximum = 3;

        private const int PickIconSize = 28;

        private readonly IProductionGraphSession session;
        private readonly Dictionary<SKBitmap, Bitmap> iconCache = [];
        private NetworkNode? domain;
        private bool disposed;
        private int refreshCount;

        public NetworkNodeSegmentViewModel(IProductionGraphSession session, NodeId id) {
            this.session = session;
            Id = id;
            session.Graph.LogisticsUpdated += OnGraphChanged;
            session.Graph.NetworksChanged += OnGraphChanged;
            Refresh();
        }

        public NodeId Id { get; }
        public event EventHandler? Refreshed;
        public event EventHandler<Network>? NetworkRequested;

        private ProductionGraph Graph => session.Graph;
        private IProductionGraphEditor Editor => session.Editor;

        public Network? Network => domain?.Network;
        public NetworkNode? Node => domain;
        public bool IsMissing => domain is not null && domain.Network is null;
        public bool IsTrain => domain?.Network?.Kind == NetworkKind.Train;

        public string GlyphKey { get; private set; } = "Kit.Glyph.Train.17";
        public string Title { get; private set; } = "";
        public string Subtitle { get; private set; } = "";
        public string AccessibleLabel => Title;

        public static string MissingHeadline => "Network missing";
        public static string MissingSentence => "This node’s network is gone. Choose another network or delete the node.";

        public IReadOnlyList<string> NetworkNames { get; private set; } = [];
        public string? SelectedNetworkName { get; private set; }
        public IReadOnlyList<string> NewNetworkActions { get; private set; } = [];
        public string? NetworkNote { get; private set; }

        public bool ShowsStation { get; private set; }
        public bool ShowsPumps { get; private set; }

        public IReadOnlyList<PickGridItem> InserterCells { get; private set; } = [];
        public PickGridItem? SelectedInserter { get; private set; }
        public string? InserterWarning { get; private set; }
        public string InserterNote { get; private set; } = "";
        public bool IsInserterOverridden { get; private set; }
        public static string InserterRevertName => "Use graph default inserter";
        public string InserterRevertHelp { get; private set; } = "";

        public int PerWagon => domain?.InsertersPerWagon ?? PerWagonMaximum;
        public string PerWagonNote => PerWagon == PerWagonMaximum ? "Twelve is the most that fit along a cargo wagon." : $"{PerWagon} per wagon.";
        public bool IsPerWagonOverridden => PerWagon != PerWagonMaximum;
        public static string PerWagonRevertName => $"Use {PerWagonMaximum} per wagon";
        public static string PerWagonRevertHelp => $"Sets it back to {PerWagonMaximum}.";

        public IReadOnlyList<PickGridItem> PumpCells { get; private set; } = [];
        public PickGridItem? SelectedPump { get; private set; }
        public string? PumpWarning { get; private set; }
        public string PumpNote { get; private set; } = "";
        public bool IsPumpOverridden { get; private set; }
        public static string PumpRevertName => "Use graph default pump";
        public string PumpRevertHelp { get; private set; } = "";

        public int PumpsPerWagon => domain?.PumpsPerWagon ?? PumpsPerWagonMaximum;
        public bool IsPumpsPerWagonOverridden => PumpsPerWagon != PumpsPerWagonMaximum;
        public static string PumpsPerWagonRevertName => $"Use {PumpsPerWagonMaximum} per wagon";
        public static string PumpsPerWagonRevertHelp => $"Sets it back to {PumpsPerWagonMaximum}.";

        public bool ShowsItems { get; private set; }
        public string? StationsHeader { get; private set; }
        public IReadOnlyList<string> Shortages { get; private set; } = [];
        public IReadOnlyList<NetworkItemRow> Items { get; private set; } = [];
        public bool PullEnabled { get; private set; }
        public string? PullHelp { get; private set; }
        public static string Footnote => NetworkText.StationFootnote;
        public bool ShowsFootnote { get; private set; }

        public void ChooseNetwork(string name) {
            if (domain is null)
                return;
            NetworkKind? kind = Network?.Kind;
            if (NewNetworkActions.Contains(name)) {
                NetworkKind created = name == "New Bot Network" ? NetworkKind.Bots : NetworkKind.Train;
                Network network = Editor.CreateNetwork(created);
                Edit(() => Editor.MoveToNetwork(Id, network.Id));
                return;
            }
            Network? target = Graph.Networks.FirstOrDefault(n => n.Name == name && (kind is null || n.Kind == kind));
            if (target is not null && !ReferenceEquals(target, Network))
                Edit(() => Editor.MoveToNetwork(Id, target.Id));
        }

        public void PickInserter(PickGridItem item) {
            if (item.Key is not IInserter inserter)
                return;
            Edit(() => Editor.SetStationInserter(Id, inserter == Graph.DefaultInserter ? null : inserter.Name));
        }

        public void RevertInserter() => Edit(() => Editor.SetStationInserter(Id, null));

        public void CommitPerWagon(int count) => Edit(() => Editor.SetInsertersPerWagon(Id, count));

        public void RevertPerWagon() => CommitPerWagon(PerWagonMaximum);

        public void PickPump(PickGridItem item) {
            if (item.Key is not IPump pump)
                return;
            Edit(() => Editor.SetStationPump(Id, pump == Graph.DefaultPump ? null : pump.Name));
        }

        public void RevertPump() => Edit(() => Editor.SetStationPump(Id, null));

        public void CommitPumpsPerWagon(int count) => Edit(() => Editor.SetPumpsPerWagon(Id, count));

        public void RevertPumpsPerWagon() => CommitPumpsPerWagon(PumpsPerWagonMaximum);

        public void DeleteNode() => Editor.DeleteNode(Id);

        public void ShowNetwork() {
            if (Network is { } network)
                NetworkRequested?.Invoke(this, network);
        }

        public void Dispose() {
            disposed = true;
            session.Graph.LogisticsUpdated -= OnGraphChanged;
            session.Graph.NetworksChanged -= OnGraphChanged;
            foreach (Bitmap bitmap in iconCache.Values)
                bitmap.Dispose();
            iconCache.Clear();
        }

        private void OnGraphChanged(object? sender, EventArgs e) {
            if (!disposed)
                Refresh();
        }

        private void Edit(Action edit) {
            int before = refreshCount;
            edit();
            if (refreshCount == before)
                Refresh();
        }

        public void Refresh() {
            if (disposed || !session.TryGetDomainNode(Id, out BaseNode? node) || node is not NetworkNode networkNode)
                return;
            refreshCount++;
            domain = networkNode;
            Network? network = networkNode.Network;
            NetworkNodeCount? count = network is null ? null : Graph.NetworkCounts.For(networkNode);
            bool hasData = Graph.NetworkFigures.HasData;
            ProductionGraph.RateUnit unit = Graph.SelectedRateUnit;

            BuildIdentity(networkNode, network);
            BuildNetwork(networkNode, network);
            BuildStation(networkNode, network, unit);
            BuildItems(networkNode, network, count, hasData, unit);
            OnPropertyChanged(string.Empty);
            Refreshed?.Invoke(this, EventArgs.Empty);
        }

        private void BuildIdentity(NetworkNode node, Network? network) {
            bool trains = network?.Kind != NetworkKind.Bots;
            GlyphKey = trains ? "Kit.Glyph.Train.17" : "Kit.Glyph.Bots.17";
            if (network is null) {
                Title = "Network node";
                Subtitle = "Network missing";
                return;
            }
            Title = network.Name;
            string[] inputs = [.. node.Inputs.Select(ItemName)];
            string[] outputs = [.. node.Outputs.Select(ItemName)];
            string detail;
            if (inputs.Length + outputs.Length == 0)
                detail = "no items yet";
            else if (trains)
                detail = inputs.Length > 0 && outputs.Length > 0 ? $"loads {inputs.Length}, unloads {NetworkText.Items(outputs.Length)}"
                    : inputs.Length > 0 ? $"loads {NetworkText.Items(inputs.Length)}" : $"unloads {NetworkText.Items(outputs.Length)}";
            else
                detail = inputs.Length > 0 && outputs.Length > 0 ? $"takes in {NetworkText.ItemList(inputs)}, gives out {NetworkText.ItemList(outputs)}"
                    : inputs.Length > 0 ? $"takes in {NetworkText.ItemList(inputs)}" : $"gives out {NetworkText.ItemList(outputs)}";
            Subtitle = $"{(trains ? "Train" : "Bot")} node · {detail}";
        }

        private void BuildNetwork(NetworkNode node, Network? network) {
            IEnumerable<Network> candidates = network is null ? Graph.Networks : Graph.Networks.Where(n => n.Kind == network.Kind);
            NetworkNames = [.. candidates.Select(n => n.Name).Distinct()];
            SelectedNetworkName = network?.Name;
            NewNetworkActions = network is null ? ["New Train Network", "New Bot Network"]
                : network.Kind == NetworkKind.Train ? ["New Train Network"] : ["New Bot Network"];
            NetworkNote = null;
            if (network is null)
                return;
            int nodes = Graph.MembersOf(network).Count();
            NetworkCount? total = Graph.NetworkCounts.For(network);
            int? required = network.Kind == NetworkKind.Train ? total?.Trains : total?.Robots;
            NetworkNote = required is int needed
                ? $"{(network.Kind == NetworkKind.Train ? NetworkText.Trains(needed) : NetworkText.Robots(needed))} · {NetworkText.Nodes(nodes)}"
                : NetworkText.Nodes(nodes);
        }

        private void BuildStation(NetworkNode node, Network? network, ProductionGraph.RateUnit unit) {
            ShowsStation = network?.Kind == NetworkKind.Train && node.Inputs.Concat(node.Outputs).Any();
            ShowsPumps = ShowsStation && node.Inputs.Concat(node.Outputs).Any(i => i.Item is IFluid);
            InserterCells = [];
            PumpCells = [];
            SelectedInserter = null;
            SelectedPump = null;
            InserterWarning = null;
            PumpWarning = null;
            InserterNote = "";
            PumpNote = "";
            IsInserterOverridden = false;
            IsPumpOverridden = false;
            if (!ShowsStation)
                return;

            DataCache? cache = Graph.LogisticsCache;
            IInserter? inserter = node.EffectiveStationInserter;
            IInserter? defaultInserter = Graph.DefaultInserter;
            InserterCells = [.. LogisticsMath.BySpeed(cache?.Inserters.Values ?? []).Select(i =>
                Cell(i, i.Icon, i == inserter, $"{NodeCardPainter.Number(LogisticsMath.InserterRate(i, Graph.Research, false))} items per second"))];
            SelectedInserter = InserterCells.FirstOrDefault(c => c.IsSelected);
            InserterWarning = InserterCells.Count == 0 ? "No inserter in this preset." : null;
            IsInserterOverridden = node.StationInserter is { } chosen && chosen != defaultInserter;
            InserterNote = inserter is null ? "" : $"{inserter.FriendlyName} · {LogisticsText.Rate(LogisticsMath.InserterRate(inserter, Graph.Research, false), unit)} each";
            if (IsInserterOverridden && defaultInserter is not null)
                InserterNote += "\nGraph default: " + defaultInserter.FriendlyName;
            InserterRevertHelp = "Sets it back to " + (defaultInserter?.FriendlyName ?? "the graph default") + ".";

            if (!ShowsPumps)
                return;
            IPump? pump = node.EffectiveStationPump;
            IPump? defaultPump = Graph.DefaultPump;
            PumpCells = [.. LogisticsMath.BySpeed(cache?.Pumps.Values ?? []).Select(p =>
                Cell(p, p.Icon, p == pump, $"{NodeCardPainter.Number(p.UnitsPerSecond)} units per second"))];
            SelectedPump = PumpCells.FirstOrDefault(c => c.IsSelected);
            PumpWarning = PumpCells.Count == 0 ? "No pump in this preset." : null;
            IsPumpOverridden = node.StationPump is { } chosenPump && chosenPump != defaultPump;
            PumpNote = pump is null ? "" : $"{pump.FriendlyName} · {LogisticsText.Rate(pump.UnitsPerSecond, unit)} each";
            if (IsPumpOverridden && defaultPump is not null)
                PumpNote += "\nGraph default: " + defaultPump.FriendlyName;
            PumpRevertHelp = "Sets it back to " + (defaultPump?.FriendlyName ?? "the graph default") + ".";
        }

        private void BuildItems(NetworkNode node, Network? network, NetworkNodeCount? count, bool hasData, ProductionGraph.RateUnit unit) {
            ShowsItems = network is not null && node.Inputs.Concat(node.Outputs).Any();
            StationsHeader = null;
            Shortages = [];
            Items = [];
            PullEnabled = false;
            PullHelp = null;
            ShowsFootnote = false;
            if (network is null)
                return;

            bool trains = network.Kind == NetworkKind.Train;
            bool figures = trains && hasData && count is not null;
            ItemQualityPair[] items = [.. node.Inputs.Concat(node.Outputs).Distinct()];
            var shortages = new List<string>();
            var rows = new List<NetworkItemRow>();
            foreach (ItemQualityPair item in items) {
                NetworkItemCount[] entries = [.. count?.Items.Where(i => i.Item == item) ?? []];
                rows.Add(BuildRow(item, entries, figures, unit));
                if (entries.Any(e => !e.Loading && e.IsShort))
                    shortages.Add(NetworkText.Shortage(Graph, Graph.NetworkCounts, network, item, unit));
            }
            Items = rows;
            Shortages = shortages;
            StationsHeader = figures ? NetworkText.Stations(count!.Stations) : null;
            ShowsFootnote = trains;

            bool anyLeft = Graph.ItemsOn(network).Any(item => !node.Outputs.Contains(item) && (trains || item.Item is not IFluid));
            PullEnabled = anyLeft;
            PullHelp = anyLeft ? null : NetworkText.AllPulled(network.Name);
        }

        private static NetworkItemRow BuildRow(ItemQualityPair item, NetworkItemCount[] entries, bool figures, ProductionGraph.RateUnit unit) {
            double multiplier = ProductionGraph.RateMultiplierFor(unit);
            string unitWord = NodeCardPainter.UnitWord(unit);
            NetworkItemCount? loading = entries.FirstOrDefault(e => e.Loading);
            NetworkItemCount? unloading = entries.FirstOrDefault(e => !e.Loading);
            string name = ItemName(item);
            var trailing = new List<string>();
            var spoken = new List<string>();
            bool isShort = unloading is { IsShort: true };
            if (loading is not null) {
                trailing.Add($"{LogisticsText.Rate(loading.InPerSec, unit)} in");
                spoken.Add($"{NodeCardPainter.Number(loading.InPerSec * multiplier)} per {unitWord} in");
            }
            if (unloading is not null) {
                if (isShort) {
                    trailing.Add($"{NodeCardPainter.Number(unloading.OutPerSec * multiplier)} of {LogisticsText.Rate(unloading.WantedOutPerSec, unit)} out");
                    spoken.Add($"{NodeCardPainter.Number(unloading.OutPerSec * multiplier)} of {NodeCardPainter.Number(unloading.WantedOutPerSec * multiplier)} per {unitWord} out");
                } else {
                    trailing.Add($"{LogisticsText.Rate(unloading.OutPerSec, unit)} out");
                    spoken.Add($"{NodeCardPainter.Number(unloading.OutPerSec * multiplier)} per {unitWord} out");
                }
            }
            string groupName = $"{name}, {string.Join(", ", spoken)}";
            if (!figures || entries.Length == 0)
                return new NetworkItemRow(item.Item?.Icon, name, string.Join(" · ", trailing), isShort, groupName, false, "", "", "", null, "");

            double loads = entries.Sum(e => e.LoadsPerMinute);
            int stations = entries.Sum(e => e.Stations);
            NetworkItemCount[] filled = [.. entries.Where(e => e.FillSeconds > 0)];
            string? note = filled.Length == 0 ? null
                : string.Join(" ", filled.Select(e => $"{(e.Loading ? "Fills" : "Empties")} a train in {NetworkText.Seconds(e.FillSeconds)}."));
            string? spokenNote = filled.Length == 0 ? null
                : string.Join(" ", filled.Select(e => $"{(e.Loading ? "Fills" : "Empties")} a train in {NetworkText.SpokenSeconds(e.FillSeconds)}."));
            string stationText = stations.ToString(DisplayCulture.Format);
            return new NetworkItemRow(item.Item?.Icon, name, string.Join(" · ", trailing), isShort, groupName, true,
                NetworkText.LoadsRate(loads), $"Loads, {NetworkText.SpokenLoadsRate(loads)}", stationText, note,
                spokenNote is null ? $"Stations, {stationText}" : $"Stations, {stationText}. {spokenNote}");
        }

        private PickGridItem Cell(IDataObjectBase data, SKBitmap? icon, bool selected, string subtitle) =>
            new(data, data.FriendlyName, subtitle, icon is null ? null : (IImage)IconBaker.GetOrBake(iconCache, icon, PickIconSize), selected, data.Available, false);

        private static string ItemName(ItemQualityPair item) {
            string name = item.Item?.FriendlyName ?? "";
            return item.Quality is { PrevQuality: not null } quality ? $"{name} ({quality.FriendlyName})" : name;
        }
    }
}
