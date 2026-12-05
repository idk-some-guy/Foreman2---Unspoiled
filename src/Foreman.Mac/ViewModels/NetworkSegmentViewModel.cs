using CommunityToolkit.Mvvm.ComponentModel;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Mac.Views.Logistics;
using Foreman.Mac.Views.Networks;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.Mac.ViewModels {
    public sealed record NetworkNodeRow(NodeId Id, SKBitmap? Icon, string Text, string? Stations, bool IsShort, string Spoken);

    public sealed class NetworkSegmentViewModel : ObservableObject, IDisposable {
        public const int MaxStripBlocks = 8;

        private const ProductionGraph.RateUnit PerSecond = ProductionGraph.RateUnit.Per1Sec;

        private readonly IProductionGraphSession session;
        private readonly string presetName;
        private bool disposed;
        private int refreshCount;

        public NetworkSegmentViewModel(IProductionGraphSession session, Network network, string presetName) {
            this.session = session;
            this.presetName = presetName;
            Network = network;
            session.Graph.LogisticsUpdated += OnGraphChanged;
            session.Graph.NetworksChanged += OnGraphChanged;
            Refresh();
        }

        public Network Network { get; }
        public bool IsTrain => Network.Kind == NetworkKind.Train;
        public event EventHandler? Refreshed;
        public event EventHandler<NodeId>? NodeRequested;
        public event EventHandler? Removed;

        private ProductionGraph Graph => session.Graph;
        private IProductionGraphEditor Editor => session.Editor;

        public string GlyphKey => IsTrain ? "Kit.Glyph.Train.17" : "Kit.Glyph.Bots.17";
        public string Title { get; private set; } = "";
        public string Subtitle { get; private set; } = "";
        public string AccessibleLabel { get; private set; } = "";
        public string Name => Network.Name;
        public string? NameError { get; private set; }

        public string FigureLabel => IsTrain ? "Round trip" : "Distance";
        public string FigureUnit => IsTrain ? "s" : "tiles";
        public string FigureSpokenUnit => IsTrain ? "seconds" : "tiles";
        public double FigureMaximum => IsTrain ? 3600 : 10000;
        public int FigureDecimals => IsTrain ? 1 : 0;
        public double? Figure => Network.Figure;
        public string FigureNote => IsTrain
            ? "Time a train takes to leave a station and come back. You type it; Foreman doesn’t path trains."
            : "Average one-way flight from pick-up to drop-off. You type it; Foreman doesn’t place roboports.";

        public int Locomotives => Network.Locomotives;
        public int Wagons => Network.Wagons;
        public int StripLocomotives { get; private set; }
        public int StripWagons { get; private set; }
        public bool StripEllipsis { get; private set; }
        public string LayoutText { get; private set; } = "";
        public string? LayoutNote { get; private set; }
        public string LayoutSpoken { get; private set; } = "";

        public bool ShowsNoData { get; private set; }
        public string NoDataHeadline { get; private set; } = "";
        public string NoDataSentence { get; private set; } = "";

        public string CountGroupTitle => IsTrain ? "Trains" : "Robots";
        public string ModeName => IsTrain ? "Train count" : "Robot count";
        public bool ModeEnabled => Network.Figure is not null;
        public int ModeIndex => Network.FixedCount is null ? 0 : 1;
        public bool IsFixed => Network.FixedCount is not null;
        public int FixedCount => Network.FixedCount ?? 1;
        public int FixedMaximum => IsTrain ? 999 : 99999;
        public string? FixedNote { get; private set; }
        public string? ConflictText { get; private set; }
        public string NeedsText { get; private set; } = "";
        public string? NeedsNote { get; private set; }
        public string NeedsSpoken { get; private set; } = "";
        public bool NeedsIsError { get; private set; }
        public bool NeedsIsStale { get; private set; }
        public bool ShowsRoboports { get; private set; }
        public string RoboportsText { get; private set; } = "";
        public string RoboportsSpoken { get; private set; } = "";
        public string? RoboportsNote { get; private set; }

        public IReadOnlyList<NetworkNodeRow> Nodes { get; private set; } = [];
        public const string NoNodesCaption = "No nodes on this network. Add one with Add… on the canvas.";

        private int AutoCount => Math.Max(1, (IsTrain ? Counts?.Trains : Counts?.Robots) ?? 1);
        private NetworkCount? Counts => Graph.NetworkCounts.For(Network);

        public bool CommitName(string text) {
            string trimmed = text.Trim();
            NameError = null;
            if (trimmed.Length == 0 || trimmed == Network.Name) {
                OnPropertyChanged(nameof(NameError));
                return false;
            }
            if (Editor.RenameNetwork(Network.Id, trimmed))
                return true;
            NameError = $"Another {(IsTrain ? "train" : "bot")} network is called {trimmed}.";
            OnPropertyChanged(nameof(NameError));
            return false;
        }

        public void RestoreName() {
            if (NameError is null)
                return;
            NameError = null;
            OnPropertyChanged(nameof(NameError));
        }

        public void CommitFigure(double? value) => Edit(() => Editor.SetNetworkFigure(Network.Id, value));

        public void CommitLayout(int locomotives, int wagons) => Edit(() => Editor.SetNetworkLayout(Network.Id, locomotives, wagons));

        public void SetMode(int index) {
            if (!ModeEnabled || index == ModeIndex)
                return;
            Edit(() => Editor.SetNetworkFixed(Network.Id, index == 1 ? AutoCount : null));
        }

        public void CommitFixed(int count) {
            if (!IsFixed)
                return;
            Edit(() => Editor.SetNetworkFixed(Network.Id, count));
        }

        public void RequestNode(NodeId id) => NodeRequested?.Invoke(this, id);

        public void Dispose() {
            disposed = true;
            session.Graph.LogisticsUpdated -= OnGraphChanged;
            session.Graph.NetworksChanged -= OnGraphChanged;
        }

        private void OnGraphChanged(object? sender, EventArgs e) {
            if (disposed)
                return;
            if (!Graph.Networks.Contains(Network))
                Removed?.Invoke(this, EventArgs.Empty);
            else
                Refresh();
        }

        private void Edit(Action edit) {
            int before = refreshCount;
            edit();
            if (refreshCount == before)
                Refresh();
        }

        public void Refresh() {
            if (disposed || !Graph.Networks.Contains(Network))
                return;
            refreshCount++;
            NetworkCount? counts = Counts;
            List<NetworkNode> members = [.. Graph.MembersOf(Network)];
            string kindName = IsTrain ? "Train" : "Bot";
            Title = Network.Name;
            Subtitle = $"{kindName} network · {NetworkText.Nodes(members.Count)}";
            AccessibleLabel = $"{Network.Name}, {kindName.ToLowerInvariant()} network, {NetworkText.Nodes(members.Count)}";

            bool hasData = Graph.NetworkFigures.HasData;
            ShowsNoData = !hasData;
            NoDataHeadline = IsTrain ? "No train data in this preset" : "No bot data in this preset";
            NoDataSentence = NetworkText.NoDataTooltip(presetName, Network.Kind);

            BuildLayout(counts, hasData);
            BuildCounts(counts);
            BuildNodes(members);
            OnPropertyChanged(string.Empty);
            Refreshed?.Invoke(this, EventArgs.Empty);
        }

        private void BuildLayout(NetworkCount? counts, bool hasData) {
            int total = Network.Locomotives + Network.Wagons;
            StripLocomotives = Math.Min(Network.Locomotives, MaxStripBlocks);
            StripWagons = Math.Min(Network.Wagons, MaxStripBlocks - StripLocomotives);
            StripEllipsis = total > MaxStripBlocks;
            LayoutText = $"{Network.Locomotives}–{Network.Wagons}";
            LayoutSpoken = $"Layout, {Counted(Network.Locomotives, "locomotive")} and {Counted(Network.Wagons, "wagon")}";
            LayoutNote = null;
            if (!IsTrain || counts is null || !hasData)
                return;
            LayoutNote = $"Each train carries {Counted((int)Math.Round(counts.StackCount), "stack")} in {Counted(Network.Wagons, "cargo wagon")}.";
            if (counts.FluidCapacity > 0 && Graph.ItemsOn(Network).Any(i => i.Item is IFluid))
                LayoutNote += $" Fluid trains carry {Math.Round(counts.FluidCapacity).ToString("N0", DisplayCulture.Format)} in {Counted(Network.Wagons, "fluid wagon")}.";
        }

        private void BuildCounts(NetworkCount? counts) {
            FixedNote = null;
            ConflictText = null;
            NeedsIsError = false;
            NeedsIsStale = false;
            NeedsNote = null;
            ShowsRoboports = false;
            RoboportsText = "";
            RoboportsSpoken = "";
            RoboportsNote = null;
            int? required = IsTrain ? counts?.Trains : counts?.Robots;
            string noun = IsTrain ? "train" : "robot";

            if (counts is { } known && Network.FixedCount is int fixedCount) {
                bool single = fixedCount == 1;
                string verb = single ? "moves" : "move";
                if (IsTrain && known.CapacityLoadsPerMinute is double loads) {
                    FixedNote = $"{Counted(fixedCount, noun)} {verb} up to {NetworkText.WagonLoads(loads)}.";
                    if (known.IsOverConstrained)
                        ConflictText = $"{(single ? "One train carries" : $"{fixedCount} trains carry")} {NetworkText.WagonLoads(loads)}, but this network moves {NetworkText.LoadsNumber(known.WagonLoadsPerMinute)}. Raise the trains or set them to Auto.";
                } else if (!IsTrain && known.CapacityPerSec is double rate) {
                    FixedNote = $"{Counted(fixedCount, noun)} {verb} up to {LogisticsText.Rate(rate, PerSecond)}.";
                    if (known.IsOverConstrained)
                        ConflictText = $"{Counted(fixedCount, noun)} {verb} {LogisticsText.Rate(rate, PerSecond)}, but this network moves {LogisticsText.Rate(known.MovedPerSec, PerSecond)}. Raise the robots or set them to Auto.";
                }
            }

            if (counts is null || counts.NeverSolved) {
                NeedsText = LogisticsText.Unsolved;
                NeedsNote = "Counts show once a solve works.";
                NeedsSpoken = $"Needs, no count yet. {NeedsNote}";
                return;
            }
            if (required is null) {
                NeedsText = LogisticsText.Unsolved;
                NeedsNote = IsTrain
                    ? "Type a round trip to count trains. Wagon loads and stations count without it."
                    : "Type a distance to count robots.";
                NeedsSpoken = $"Needs, no count yet. {NeedsNote}";
                return;
            }

            NeedsText = Counted(required.Value, noun);
            string detail = IsTrain ? TrainDetail(counts) : RobotDetail(counts);
            NeedsNote = detail;
            NeedsSpoken = $"Needs, {NeedsText}. {(IsTrain ? TrainSpoken(counts) : detail)}";
            if (counts.IsOverConstrained) {
                NeedsIsError = true;
                NeedsNote = $"Over by {Counted(counts.OverBy, noun)}.";
                NeedsSpoken = $"Needs, {NeedsText}. {NeedsNote}";
            } else if (counts.Stale) {
                NeedsIsStale = true;
                NeedsNote = "These counts are from the last solve that worked.";
                NeedsSpoken = $"Needs, {NeedsText}. {NeedsNote}";
            }

            if (!IsTrain && counts.Roboports is int roboports) {
                ShowsRoboports = true;
                RoboportsText = NetworkText.Roboports(roboports);
                RoboportsSpoken = $"Roboports, {roboports.ToString(DisplayCulture.Format)}";
                if (Graph.NetworkFigures.Roboport is { } roboport && counts.EnergyPerTrip is double energy)
                    RoboportsNote = $"Each trip uses {NetworkText.Energy(energy)}. A roboport charges {roboport.ChargingStations} robots at {NetworkText.Power(roboport.ChargingWatts)} each.";
            }
        }

        private string TrainDetail(NetworkCount counts) {
            string tail = $"{NetworkText.WagonLoads(counts.WagonLoadsPerMinute)} over a {NetworkText.Seconds(Network.RoundTripSeconds ?? 0)} round trip.";
            return counts.CargoTrains > 0 && counts.FluidTrains > 0
                ? $"{Counted(counts.CargoTrains ?? 0, "cargo train")} and {Counted(counts.FluidTrains ?? 0, "fluid train")}. {tail}"
                : tail;
        }

        private string TrainSpoken(NetworkCount counts) {
            double seconds = Math.Round(Network.RoundTripSeconds ?? 0, 1);
            string loads = $"{NetworkText.LoadsNumber(counts.WagonLoadsPerMinute)} wagon loads per minute over a {seconds.ToString("0.#", DisplayCulture.Format)} second round trip.";
            return counts.CargoTrains > 0 && counts.FluidTrains > 0
                ? $"{Counted(counts.CargoTrains ?? 0, "cargo train")} and {Counted(counts.FluidTrains ?? 0, "fluid train")}. {loads}"
                : loads;
        }

        private static string RobotDetail(NetworkCount counts) {
            string speed = Math.Round(counts.SpeedTilesPerSecond ?? 0, 2).ToString("0.##", DisplayCulture.Format);
            return $"{NetworkText.Seconds(counts.FlightSeconds ?? 0)} round trip at {speed} tiles/s, plus {NetworkText.Seconds(counts.ChargeSeconds ?? 0)} charging. Each robot carries {NetworkText.Items(counts.RobotCargo ?? 0)}.";
        }

        private void BuildNodes(List<NetworkNode> members) {
            NetworkReport report = Graph.NetworkCounts;
            bool hasData = Graph.NetworkFigures.HasData;
            Nodes = [.. members.Select(member => {
                NetworkNodeCount? count = report.For(member);
                return RowFor(member, count, hasData);
            })];
        }

        private NetworkNodeRow RowFor(NetworkNode node, NetworkNodeCount? count, bool hasData) {
            string[] inputs = [.. node.Inputs.Select(i => i.FriendlyName ?? "")];
            string[] outputs = [.. node.Outputs.Select(i => i.FriendlyName ?? "")];
            string text;
            if (inputs.Length + outputs.Length == 0)
                text = "No items yet";
            else {
                string take = IsTrain ? "loads " : "takes in ", give = IsTrain ? "unloads " : "gives out ";
                text = inputs.Length > 0 && outputs.Length > 0
                    ? $"{Capitalized(take)}{NetworkText.ItemList(inputs)}, {give}{NetworkText.ItemList(outputs)}"
                    : inputs.Length > 0 ? $"{Capitalized(take)}{NetworkText.ItemList(inputs)}" : $"{Capitalized(give)}{NetworkText.ItemList(outputs)}";
            }
            string? stations = IsTrain && hasData && count is not null && inputs.Length + outputs.Length > 0 ? NetworkText.Stations(count.Stations) : null;
            bool isShort = count?.IsShort == true;
            string spoken = text + (stations is null ? "" : ", " + stations) + (isShort ? ", short" : "");
            SKBitmap? icon = node.Inputs.Concat(node.Outputs).Select(i => i.Item?.Icon).FirstOrDefault(i => i is not null);
            NodeId id = session.View.Nodes.FirstOrDefault(n => session.TryGetDomainNode(n.Id, out BaseNode? domain) && ReferenceEquals(domain, node))?.Id ?? NodeId.Invalid;
            return new NetworkNodeRow(id, icon, text, stations, isShort, spoken);
        }

        private static string Capitalized(string text) => char.ToUpperInvariant(text[0]) + text[1..];

        private static string Counted(int n, string word) => n.ToString(DisplayCulture.Format) + " " + word + (n == 1 ? "" : "s");
    }
}
