using CommunityToolkit.Mvvm.ComponentModel;
using Foreman.Graph;
using Foreman.App.Canvas;
using Foreman.App.Views.Logistics;
using Foreman.App.Views.Networks;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.App.ViewModels {
    public sealed record SiloCargoRow(ItemQualityPair Item, SKBitmap? Icon, string Name, string Trailing, string Spoken, string RateName, int RateIndex, double ManualValue,
        string ManualName, string PerRocket, string PerRocketNote, string PerRocketSpoken);

    public sealed record SiloCycleRow(string Label, string? Sub, string Value, string Spoken);

    public sealed class SiloSegmentViewModel : ObservableObject, IDisposable {
        public const int SilosMaximum = 999;
        public const double LaunchMinimum = 1;
        public const double LaunchMaximum = 600;

        private readonly GraphViewer viewer;
        private readonly NodeId id;
        private readonly string presetName;
        private int refreshCount;
        private bool disposed;
        private RocketSiloNode? domain;
        private SiloCount? count;

        public SiloSegmentViewModel(GraphViewer viewer, NodeId id, string presetName) {
            this.viewer = viewer;
            this.id = id;
            this.presetName = presetName;
            viewer.Graph.LogisticsUpdated += OnLogisticsUpdated;
            Refresh();
        }

        public event EventHandler? Refreshed;

        private ProductionGraph Graph => viewer.Graph;
        private IProductionGraphEditor Editor => viewer.Session.Editor;

        public static string EmptyCargoCaption => "No cargo. The silo makes rocket parts for other nodes. Link a launchable item into it to launch that item instead.";
        public static string NoDataHeadline => "No rocket data in this preset";
        public static string OverlapNote => "The silo crafts the next rocket’s parts during a launch, so a cycle is the longer of the two.";
        public static string NoOverlapNote => "The silo can’t craft during a launch, so a cycle adds the two.";
        public static string LaunchRevertName => "Use derived launch time";

        public bool HasCargo { get; private set; }
        public string Subtitle { get; private set; } = "";
        public IReadOnlyList<SiloCargoRow> Cargo { get; private set; } = [];
        public bool ShowsNoData { get; private set; }
        public string NoDataSentence => NetworkText.SiloNoDataSentence(presetName);

        public string RocketsText { get; private set; } = "";
        public string RocketsSpoken { get; private set; } = "";
        public IReadOnlyList<SiloCycleRow> Cycle { get; private set; } = [];
        public string CycleNote { get; private set; } = "";

        public double LaunchValue { get; private set; }
        public bool IsLaunchTyped { get; private set; }
        public string? LaunchNote { get; private set; }
        public string LaunchRevertHelp { get; private set; } = "";

        public int ModeIndex { get; private set; }
        public bool IsFixed => ModeIndex == 1;
        public int SilosValue { get; private set; } = 1;
        public string NeedsText { get; private set; } = "";
        public string NeedsSpoken { get; private set; } = "";
        public string NeedsNote { get; private set; } = "";
        public bool NeedsIsError { get; private set; }
        public string? ConflictText { get; private set; }

        public static string SubtitleFor(int cargoItems) =>
            cargoItems == 0 ? "Rocket silo · no cargo" : $"Rocket silo · {cargoItems.ToString(DisplayCulture.Format)} cargo {(cargoItems == 1 ? "item" : "items")}";

        public void ChooseCargoRate(ItemQualityPair item, int index) {
            if (domain is null)
                return;
            if (index == 0)
                Edit(() => Editor.SetCargoRate(id, item, RateType.Auto, 0));
            else if (domain.RateFor(item).RateType != RateType.Manual)
                Edit(() => Editor.SetCargoRate(id, item, RateType.Manual, Received(domain, item)));
        }

        public void CommitCargoRate(ItemQualityPair item, double perUnit) {
            if (domain is null || domain.RateFor(item).RateType != RateType.Manual)
                return;
            double perSec = perUnit / ProductionGraph.RateMultiplierFor(Graph.SelectedRateUnit);
            Edit(() => Editor.SetCargoRate(id, item, RateType.Manual, perSec));
        }

        public void CommitLaunch(double seconds) {
            double? derived = domain?.Silo.DerivedLaunchSeconds;
            double? value = derived is double d && Math.Abs(seconds - d) < 1e-9 ? null : seconds;
            Edit(() => Editor.SetLaunchSeconds(id, value));
        }

        public void RevertLaunch() => Edit(() => Editor.SetLaunchSeconds(id, null));

        public void SetMode(int index) {
            if (domain is null || (index == 1) == (domain.RateType == RateType.Manual))
                return;
            BaseNodeController? controller = Editor.RequestNodeController(id);
            if (controller is null)
                return;
            Edit(() => {
                if (index == 1) {
                    controller.SetDesiredSetValue(Math.Max(1, count?.Silos ?? 1));
                    controller.SetRateType(RateType.Manual);
                } else
                    controller.SetRateType(RateType.Auto);
                Graph.UpdateNodeValues();
            });
        }

        public void CommitSilos(int silos) {
            if (domain is null || domain.RateType != RateType.Manual || Editor.RequestNodeController(id) is not { } controller)
                return;
            Edit(() => {
                controller.SetDesiredSetValue(silos);
                Graph.UpdateNodeValues();
            });
        }

        public void Dispose() {
            disposed = true;
            viewer.Graph.LogisticsUpdated -= OnLogisticsUpdated;
        }

        private void OnLogisticsUpdated(object? sender, EventArgs e) {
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
            if (disposed || !viewer.Session.TryGetDomainNode(id, out BaseNode? node) || node is not RocketSiloNode silo)
                return;
            refreshCount++;
            domain = silo;
            count = Graph.NetworkCounts.For(silo);
            HasCargo = silo.HasCargo;
            Subtitle = SubtitleFor(silo.CargoItems.Count);
            ProductionGraph.RateUnit unit = Graph.SelectedRateUnit;

            BuildCargo(silo, unit);
            BuildLaunch(silo, count);
            BuildSilos(silo, count);
            OnPropertyChanged(string.Empty);
            Refreshed?.Invoke(this, EventArgs.Empty);
        }

        private static double Received(RocketSiloNode silo, ItemQualityPair item) => silo.InputLinks.Where(l => l.Item == item).Sum(l => l.ThroughputPerSec);

        private void BuildCargo(RocketSiloNode silo, ProductionGraph.RateUnit unit) {
            double multiplier = ProductionGraph.RateMultiplierFor(unit);
            double? lift = Graph.NetworkFigures.RocketLiftWeight;
            Cargo = [.. silo.CargoItems.Select(item => {
                string name = item.FriendlyName ?? "";
                CargoRate rate = silo.RateFor(item);
                double received = Received(silo, item);
                int perRocket = silo.ItemsPerRocket(item);
                double weight = item.Item is DataCaching.DataTypes.IItem value ? value.Weight : 0;
                string note = lift is double l ? $"{NetworkText.Weight(weight)} each. A rocket lifts {NetworkText.Weight(l)}." : "";
                string spokenNote = lift is double sl ? $"{NetworkText.SpokenWeight(weight)} each. A rocket lifts {NetworkText.SpokenWeight(sl)}." : "";
                return new SiloCargoRow(item, item.Item?.Icon, name, LogisticsText.Rate(received, unit) + " in", $"Cargo, {name}", $"Rate for {name}",
                    rate.RateType == RateType.Manual ? 1 : 0, rate.DesiredPerSec * multiplier, $"Manual rate for {name}",
                    perRocket.ToString(DisplayCulture.Format), note, $"Per rocket, {perRocket.ToString(DisplayCulture.Format)}. {spokenNote}");
            })];
        }

        private void BuildLaunch(RocketSiloNode silo, SiloCount? silos) {
            ShowsNoData = HasCargo && silos is { HasData: false };
            double? derived = silo.Silo.DerivedLaunchSeconds;
            IsLaunchTyped = silo.TypedLaunchSeconds is double typed && (derived is null || Math.Abs(typed - derived.Value) > 1e-9);
            LaunchValue = Math.Clamp(silo.LaunchSeconds, LaunchMinimum, LaunchMaximum);
            LaunchNote = derived is double d ? $"Derived from the preset: {NetworkText.Seconds(d)}." : null;
            LaunchRevertHelp = "Sets it back to " + (derived is double s ? NetworkText.Seconds(s) : "the derived time") + ".";
            Cycle = [];
            RocketsText = "";
            RocketsSpoken = "";
            CycleNote = "";
            if (silos is null || !HasCargo)
                return;

            RocketsText = NetworkText.RocketsNumber(silos.RocketsPerMinute) + "/min";
            RocketsSpoken = $"Rockets, {NetworkText.RocketsNumber(silos.RocketsPerMinute)} per minute";
            double productivity = silo.GetProductivityBonus() + 1;
            string craftSub = $"{silo.Silo.PartsPerRocket.ToString(DisplayCulture.Format)} parts ÷ {Plain(productivity)} × {Plain(silo.RecipeDefinition.Time)} s ÷ {Plain(silo.GetAssemblerSpeed())} speed";
            Cycle = [
                new SiloCycleRow("Craft parts", craftSub, NetworkText.Seconds(silos.CraftSeconds), $"Craft parts, {NetworkText.SpokenSeconds(silos.CraftSeconds)}"),
                new SiloCycleRow("Launch", IsLaunchTyped ? "Typed" : "From the preset", NetworkText.Seconds(silos.LaunchSeconds), $"Launch, {NetworkText.SpokenSeconds(silos.LaunchSeconds)}"),
                new SiloCycleRow("Cycle", null, NetworkText.Seconds(silos.CycleSeconds), $"Cycle, {NetworkText.SpokenSeconds(silos.CycleSeconds)}"),
            ];
            CycleNote = silos.Overlaps ? OverlapNote : NoOverlapNote;
        }

        private static string Plain(double value) => Math.Round(value, 2).ToString("0.##", DisplayCulture.Format);

        private void BuildSilos(RocketSiloNode silo, SiloCount? silos) {
            ModeIndex = silo.RateType == RateType.Manual ? 1 : 0;
            SilosValue = Math.Clamp(ModeIndex == 1 ? silos?.FixedSilos ?? (int)Math.Ceiling(silo.DesiredSetValue) : silos?.Silos ?? 1, 1, SilosMaximum);
            NeedsText = "";
            NeedsNote = "";
            NeedsSpoken = "";
            NeedsIsError = false;
            ConflictText = null;
            if (silos is null || !HasCargo)
                return;

            NeedsText = NetworkText.Silos(silos.Silos);
            double worth = Math.Round(silos.SilosWorth, 1);
            string worthText = worth == 1 ? "1 silo’s" : $"{NetworkText.RocketsNumber(silos.SilosWorth)} silos’";
            NeedsNote = $"{worthText} worth of work: {NetworkText.Rockets(silos.WantedRocketsPerMinute)} at one rocket per {NetworkText.Seconds(silos.CycleSeconds)} each.";
            if (silos.IsOverConstrained && silos.FixedSilos is int fixedSilos) {
                string launches = NetworkText.Rockets(fixedSilos * 60 / silos.CycleSeconds);
                string head = fixedSilos == 1 ? $"One silo launches {launches}" : $"{fixedSilos.ToString(DisplayCulture.Format)} silos launch {launches}";
                ConflictText = $"{head}, but the cargo needs {NetworkText.RocketsNumber(silos.WantedRocketsPerMinute)}. Raise the silos or set them to Auto.";
                NeedsIsError = true;
                NeedsNote = $"Over by {NetworkText.Silos(silos.OverBy)}.";
            }
            NeedsSpoken = $"Needs, {NeedsText}. {NeedsNote}";
        }
    }
}
