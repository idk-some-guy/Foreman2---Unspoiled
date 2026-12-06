using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.App.Canvas;
using Foreman.App.Views;
using Foreman.App.Views.Research;
using Foreman.Models;
using Foreman.Models.Nodes;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.App.ViewModels {
    public sealed partial class RecipeSegmentViewModel : ObservableObject {
        private const int PickIconSize = 28;

        private readonly IRecipeNodeViewModel node;
        public IRecipeNodeViewModel Node => node;
        private readonly GraphViewer viewer;
        private readonly RecipeNodeController controller;

        private DataCache Cache { get; }
        private readonly Action? requestRedraw;
        private readonly Dictionary<SKBitmap, Bitmap> iconCache = [];
        private readonly Dictionary<SKBitmap, Bitmap> cardIconCache = [];
        private bool suppressWrites;

        [ObservableProperty]
        private bool isFixedRate;

        [ObservableProperty]
        private double assemblerCount;

        [ObservableProperty]
        private bool lowPriority;

        [ObservableProperty]
        private bool isKeyNode;

        [ObservableProperty]
        private string keyNodeTitle = "";

        [ObservableProperty]
        private double avgNeighbours;

        [ObservableProperty]
        private double extraProductivityPercent;

        public PickGridItem? SelectedAssembler { get; private set; }
        public IImage? SelectedAssemblerIcon { get; private set; }
        public string SelectedAssemblerName { get; private set; } = "";
        public string AssemblerStats { get; private set; } = "";
        public IReadOnlyList<PickGridItem> AssemblerOptions { get; private set; } = [];
        public bool ShowsFuel { get; private set; }
        public PickGridItem? SelectedFuel { get; private set; }
        public IReadOnlyList<PickGridItem> FuelOptions { get; private set; } = [];

        public string ModulesTitle { get; private set; } = "";
        public int ModuleSlotCount { get; private set; }
        public bool HasModuleSlots { get; private set; }
        public IReadOnlyList<PickGridItem> EquippedModules { get; private set; } = [];
        public IReadOnlyList<PickGridItem> ModuleOptions { get; private set; } = [];
        public bool HasModuleOptions { get; private set; }

        public bool HasBeacon { get; private set; }
        public string BeaconName { get; private set; } = "-none-";
        public PickGridItem? SelectedBeacon { get; private set; }
        public IImage? SelectedBeaconIcon { get; private set; }
        public IReadOnlyList<PickGridItem> BeaconOptions { get; private set; } = [];
        public int BeaconModuleSlotCount { get; private set; }
        public IReadOnlyList<PickGridItem> EquippedBeaconModules { get; private set; } = [];
        public IReadOnlyList<PickGridItem> BeaconModuleOptions { get; private set; } = [];
        public bool HasBeaconModuleOptions { get; private set; }

        public bool ShowsQuality { get; private set; }
        public IReadOnlyList<PickGridItem> QualityOptions { get; private set; } = [];
        public string CurrentQualityName { get; private set; } = "";
        public SKBitmap? CurrentQualityIcon { get; private set; }

        public bool ShowsRecipeQualityRow { get; private set; }
        public bool ShowsRecipeQualityGroup { get; private set; }
        public string RecipeQualityName { get; private set; } = "";
        public SKBitmap? RecipeQualityIcon { get; private set; }
        public string? RecipeQualityNote { get; private set; }
        public string RecipeQualityHelp { get; private set; } = "";
        public bool ShowsRecipeQualityWarning { get; private set; }
        public string RecipeQualitySentence { get; private set; } = "";
        public string SwitchQualityLabel { get; private set; } = "";
        public string SwitchQualityContent => Foreman.Kit.Platform.AccessKeys.Escape(SwitchQualityLabel);
        public string SwitchQualityHelp { get; private set; } = "";

        public IReadOnlyList<InputInserterViewModel> InserterInputs { get; private set; } = [];
        public event EventHandler? InsertersRefreshed;

        public SiloSegmentViewModel? Silo { get; }

        public RecipeCardViewModel? Card { get; private set; }
        public bool HasCard => Card is not null;

        public bool HasRecipeError { get; private set; }

        [ObservableProperty]
        private double beaconCount;

        [ObservableProperty]
        private double beaconsPerAssembler;

        [ObservableProperty]
        private double beaconsTotal;

        public bool ShowsNeighbours { get; private set; }
        public bool ShowsExtraProductivity { get; private set; }
        public string? ExtraProductivityNote { get; private set; }

        public RecipeSegmentViewModel(IRecipeNodeViewModel node, GraphViewer viewer, DataCache cache, Action? requestRedraw = null) {
            this.node = node;
            this.viewer = viewer;
            Cache = cache;
            this.requestRedraw = requestRedraw;
            if (viewer.Session.Editor.RequestNodeController(node.Id) is not RecipeNodeController requestedController)
                throw new InvalidOperationException("Recipe node has no controller.");
            controller = requestedController;
            if (node is IRocketSiloNodeViewModel)
                Silo = new SiloSegmentViewModel(viewer, node.Id, cache.PresetName ?? "");
            Refresh();
            viewer.Graph.LogisticsUpdated += OnLogisticsUpdated;
        }

        public void Detach() {
            viewer.Graph.LogisticsUpdated -= OnLogisticsUpdated;
            Silo?.Dispose();
        }

        private void OnLogisticsUpdated(object? sender, EventArgs e) => RefreshInserters();

        private void RefreshInserters() {
            IReadOnlyList<ItemQualityPair> cargo = (node as IRocketSiloNodeViewModel)?.CargoItems ?? [];
            List<ItemQualityPair> wanted = [.. node.Inputs.Where(i => i.Item is not IFluid && !cargo.Contains(i))];
            if (InserterInputs.Select(v => v.Item).SequenceEqual(wanted))
                foreach (InputInserterViewModel input in InserterInputs)
                    input.Refresh();
            else
                InserterInputs = [.. wanted.Select(i => InserterInputs.FirstOrDefault(v => v.Item == i) ?? new InputInserterViewModel(viewer, node.Id, i, Cache, iconCache))];
            InsertersRefreshed?.Invoke(this, EventArgs.Empty);
        }

        //suppressWrites stops Refresh's assignments from round-tripping back through the controller
        public void Refresh() {
            suppressWrites = true;
            IsFixedRate = node.RateType == RateType.Manual;
            AssemblerCount = IsFixedRate ? node.DesiredSetValue : node.ActualSetValue;
            LowPriority = node.LowPriority;
            IsKeyNode = node.KeyNode;
            KeyNodeTitle = node.KeyNodeTitle;
            AvgNeighbours = node.NeighbourCount;
            ExtraProductivityPercent = node.ExtraProductivity * 100;
            BeaconCount = node.BeaconCount;
            BeaconsPerAssembler = node.BeaconsPerAssembler;
            BeaconsTotal = node.BeaconsConst;
            RefreshComputed();
            suppressWrites = false;
            RefreshInserters();
        }

        private void RefreshComputed() {
            SelectedAssembler = BuildItem(node.SelectedAssembler.Assembler, node.SelectedAssembler.Icon, isSelected: true,
                isAvailable: node.SelectedAssembler.Assembler.Available && !node.SelectedAssembler.Assembler.IsMissing);
            OnPropertyChanged(nameof(SelectedAssembler));
            SelectedAssemblerIcon = SelectedAssembler?.Icon;
            OnPropertyChanged(nameof(SelectedAssemblerIcon));
            SelectedAssemblerName = SelectedAssembler?.Name ?? "";
            OnPropertyChanged(nameof(SelectedAssemblerName));
            AssemblerStats = BuildStats();
            OnPropertyChanged(nameof(AssemblerStats));
            AssemblerOptions = BuildAssemblerOptions();
            OnPropertyChanged(nameof(AssemblerOptions));
            ShowsFuel = node.SelectedAssembler.Assembler.IsBurner;
            OnPropertyChanged(nameof(ShowsFuel));
            FuelOptions = ShowsFuel ? BuildFuelOptions() : [];
            OnPropertyChanged(nameof(FuelOptions));
            SelectedFuel = ShowsFuel && node.Fuel is IItem currentFuel
                ? BuildItem(currentFuel, currentFuel.Icon, isSelected: true, isAvailable: currentFuel.Available, isMissing: currentFuel.IsMissing)
                : null;
            OnPropertyChanged(nameof(SelectedFuel));

            ShowsNeighbours = node.SelectedAssembler.Assembler.EntityType == EntityType.Reactor;
            OnPropertyChanged(nameof(ShowsNeighbours));

            ShowsExtraProductivity = node.BaseRecipe is not { Recipe: IRecipe productivityRecipe }
                || productivityRecipe.HasProductivityResearch
                || node.SelectedAssembler.Assembler.EntityType == EntityType.Miner
                || viewer.Graph.EnableExtraProductivityForNonMiners
                || node.HasResearchProductivity;
            OnPropertyChanged(nameof(ShowsExtraProductivity));

            ExtraProductivityNote = !node.HasResearchProductivity ? null
                : node.ProductivityAtRecipeLimit && node.MaxProductivityBonus > 0
                    ? $"Research adds {ResearchText.Percent(node.ResearchProductivity)}. The total stops at the recipe\u2019s limit of {ResearchText.Percent(node.MaxProductivityBonus)}."
                    : $"Research adds {ResearchText.Percent(node.ResearchProductivity)}. This value adds on top.";
            OnPropertyChanged(nameof(ExtraProductivityNote));

            HasRecipeError = node.BaseRecipe.Recipe?.IsMissing == true;
            OnPropertyChanged(nameof(HasRecipeError));

            Card = !HasRecipeError && node.BaseRecipe is { Recipe: IRecipe cardRecipe } ? RecipeCardViewModel.Build(cardRecipe, cardIconCache) : null;
            OnPropertyChanged(nameof(Card));
            OnPropertyChanged(nameof(HasCard));

            RefreshModules();
            RefreshBeacon();
            RefreshQuality();
            Silo?.Refresh();
        }

        private void RefreshModules() {
            IAssembler assembler = node.SelectedAssembler.Assembler;
            ModulesTitle = $"Modules ({node.AssemblerModules.Count}/{assembler.ModuleSlots})";
            OnPropertyChanged(nameof(ModulesTitle));
            ModuleSlotCount = assembler.ModuleSlots;
            OnPropertyChanged(nameof(ModuleSlotCount));
            HasModuleSlots = assembler.ModuleSlots > 0;
            OnPropertyChanged(nameof(HasModuleSlots));

            List<IModule> eligible = GetAssemblerModuleOptions();
            EquippedModules = [.. node.AssemblerModules.Select((pair, i) => BuildItem(pair.Module, pair.Icon, isSelected: false,
                isAvailable: !pair.Module.IsMissing && pair.Module.Available && pair.Module.Enabled && eligible.Contains(pair.Module) && i < assembler.ModuleSlots))];
            OnPropertyChanged(nameof(EquippedModules));

            ModuleOptions = [.. eligible.Select(module => BuildItem(module,
                new ModuleQualityPair(module, node.SelectedAssembler.Quality).Icon, isSelected: false,
                isAvailable: module.Available && !module.IsMissing))];
            OnPropertyChanged(nameof(ModuleOptions));
            HasModuleOptions = ModuleOptions.Count > 0;
            OnPropertyChanged(nameof(HasModuleOptions));
        }

        private List<IModule> GetAssemblerModuleOptions() =>
            node.SelectedAssembler.Assembler.AllowModules && node.BaseRecipe is { Recipe: IRecipe recipe }
                ? [.. recipe.AssemblerModules.Intersect(node.SelectedAssembler.Assembler.Modules).Where(m => m.Enabled).OrderBy(m => m.LFriendlyName)]
                : [];

        public void AddModule(PickGridItem item) {
            if (item.Key is not IModule module || node.AssemblerModules.Count >= node.SelectedAssembler.Assembler.ModuleSlots)
                return;
            controller.AddAssemblerModule(new ModuleQualityPair(module, node.SelectedAssembler.Quality));
            viewer.Graph.UpdateNodeValues();
            RefreshComputed();
            requestRedraw?.Invoke();
        }

        public void EquipModuleAt(PickGridItem item, int equippedSlotIndex) {
            if (item.Key is not IModule module || node.SelectedAssembler.Assembler.ModuleSlots == 0)
                return;
            if (equippedSlotIndex < 0 || equippedSlotIndex >= node.AssemblerModules.Count) {
                AddModule(item);
                return;
            }
            controller.ReplaceAssemblerModule(equippedSlotIndex, new ModuleQualityPair(module, node.SelectedAssembler.Quality));
            viewer.Graph.UpdateNodeValues();
            RefreshComputed();
            requestRedraw?.Invoke();
        }

        public void RemoveEquippedModule(PickGridItem item) {
            int index = IndexOf(EquippedModules, item);
            if (index < 0)
                return;
            controller.RemoveAssemblerModule(index);
            viewer.Graph.UpdateNodeValues();
            RefreshComputed();
            requestRedraw?.Invoke();
        }

        private void RefreshBeacon() {
            BeaconQualityPair selected = node.SelectedBeacon;
            HasBeacon = selected;
            OnPropertyChanged(nameof(HasBeacon));
            BeaconName = selected.Beacon?.FriendlyName ?? "-none-";
            OnPropertyChanged(nameof(BeaconName));
            SelectedBeacon = selected.Beacon is IBeacon beacon
                ? BuildItem(beacon, selected.Icon, isSelected: true, isAvailable: beacon.Available && !beacon.IsMissing)
                : null;
            OnPropertyChanged(nameof(SelectedBeacon));
            SelectedBeaconIcon = SelectedBeacon?.Icon;
            OnPropertyChanged(nameof(SelectedBeaconIcon));

            BeaconOptions = BuildBeaconOptions();
            OnPropertyChanged(nameof(BeaconOptions));

            List<IModule> eligible = GetBeaconModuleOptions();
            int slots = selected.Beacon is IBeacon beaconForSlots ? beaconForSlots.ModuleSlots : 0;
            BeaconModuleSlotCount = slots;
            OnPropertyChanged(nameof(BeaconModuleSlotCount));
            EquippedBeaconModules = [.. node.BeaconModules.Select((pair, i) => BuildItem(pair.Module, pair.Icon, isSelected: false,
                isAvailable: !pair.Module.IsMissing && pair.Module.Available && pair.Module.Enabled && eligible.Contains(pair.Module) && i < slots))];
            OnPropertyChanged(nameof(EquippedBeaconModules));

            BeaconModuleOptions = [.. eligible.Select(module => BuildItem(module,
                new ModuleQualityPair(module, node.SelectedAssembler.Quality).Icon, isSelected: false,
                isAvailable: module.Available && !module.IsMissing))];
            OnPropertyChanged(nameof(BeaconModuleOptions));
            HasBeaconModuleOptions = BeaconModuleOptions.Count > 0;
            OnPropertyChanged(nameof(HasBeaconModuleOptions));
        }

        private IReadOnlyList<PickGridItem> BuildBeaconOptions() {
            if (node.BaseRecipe is not { Recipe: IRecipe recipe } || !node.SelectedAssembler.Assembler.AllowBeacons)
                return [];
            List<IModule> compatibleModules = [.. recipe.BeaconModules];
            return [.. Cache.Beacons.Values.Where(b => b.Enabled && compatibleModules.Any(m => b.Modules.Contains(m)))
                .Select(beacon => {
                    var pair = new BeaconQualityPair(beacon, node.SelectedAssembler.Quality);
                    bool isSelected = node.SelectedBeacon is { Beacon: IBeacon selectedBeacon }
                        && selectedBeacon == beacon && node.SelectedBeacon.Quality == node.SelectedAssembler.Quality;
                    return BuildItem(beacon, pair.Icon, isSelected, isAvailable: beacon.Available, isMissing: beacon.IsMissing);
                })];
        }

        private List<IModule> GetBeaconModuleOptions() =>
            node.SelectedAssembler.Assembler.AllowBeacons && node.SelectedBeacon.Beacon is IBeacon beacon && node.BaseRecipe is { Recipe: IRecipe recipe }
                ? [.. recipe.BeaconModules.Intersect(beacon.Modules).Where(m => m.Enabled).OrderBy(m => m.LFriendlyName)]
                : [];

        public void PickBeacon(PickGridItem item) {
            if (item.Key is not IBeacon beacon)
                return;
            controller.SetBeacon(new BeaconQualityPair(beacon, node.SelectedAssembler.Quality));
            viewer.Graph.UpdateNodeValues();
            Refresh();
            requestRedraw?.Invoke();
        }

        public void ClearBeacon() {
            controller.ClearBeacon();
            viewer.Graph.UpdateNodeValues();
            Refresh();
            requestRedraw?.Invoke();
        }

        public void EquipBeaconModuleAt(PickGridItem item, int equippedSlotIndex) {
            if (item.Key is not IModule module || node.SelectedBeacon.Beacon is not IBeacon beacon || beacon.ModuleSlots == 0)
                return;
            if (equippedSlotIndex < 0 || equippedSlotIndex >= node.BeaconModules.Count) {
                AddBeaconModule(item);
                return;
            }
            controller.ReplaceBeaconModule(equippedSlotIndex, new ModuleQualityPair(module, node.SelectedAssembler.Quality));
            viewer.Graph.UpdateNodeValues();
            RefreshComputed();
            requestRedraw?.Invoke();
        }

        public void AddBeaconModule(PickGridItem item) {
            if (item.Key is not IModule module || node.SelectedBeacon.Beacon is not IBeacon beacon || node.BeaconModules.Count >= beacon.ModuleSlots)
                return;
            controller.AddBeaconModule(new ModuleQualityPair(module, node.SelectedAssembler.Quality));
            viewer.Graph.UpdateNodeValues();
            RefreshComputed();
            requestRedraw?.Invoke();
        }

        public void RemoveEquippedBeaconModule(PickGridItem item) {
            int index = IndexOf(EquippedBeaconModules, item);
            if (index < 0)
                return;
            controller.RemoveBeaconModule(index);
            viewer.Graph.UpdateNodeValues();
            RefreshComputed();
            requestRedraw?.Invoke();
        }

        partial void OnBeaconCountChanged(double value) {
            if (suppressWrites || node.BeaconCount == value)
                return;
            controller.SetBeaconCount(value);
            viewer.Graph.UpdateNodeValues();
            RefreshComputed();
            requestRedraw?.Invoke();
        }

        partial void OnBeaconsPerAssemblerChanged(double value) {
            if (suppressWrites || node.BeaconsPerAssembler == value)
                return;
            controller.SetBeaconsPerAssembler(value);
            RefreshComputed();
            requestRedraw?.Invoke();
        }

        partial void OnBeaconsTotalChanged(double value) {
            if (suppressWrites || node.BeaconsConst == value)
                return;
            controller.SetBeaconsCont(value);
            RefreshComputed();
            requestRedraw?.Invoke();
        }

        private void RefreshQuality() {
            List<IQuality> qualities = [.. Cache.AvailableQualities.Where(q => q.Enabled)];
            ShowsQuality = qualities.Count > 0;
            OnPropertyChanged(nameof(ShowsQuality));
            QualityOptions = [.. qualities.Select(quality => BuildItem(quality, quality.Icon,
                isSelected: quality == node.SelectedAssembler.Quality, isAvailable: quality.Available && !quality.IsMissing))];
            OnPropertyChanged(nameof(QualityOptions));
            CurrentQualityName = node.SelectedAssembler.Quality.FriendlyName ?? "";
            OnPropertyChanged(nameof(CurrentQualityName));
            CurrentQualityIcon = node.SelectedAssembler.Quality.Icon;
            OnPropertyChanged(nameof(CurrentQualityIcon));
            RefreshRecipeQuality(qualities.Count);
        }

        private void RefreshRecipeQuality(int enabledQualityCount) {
            IQuality lowest = RecipeQualityLock.LowestEnabled(Cache);
            IQuality? recipeQuality = node.BaseRecipe.Quality;
            bool cannotSet = node.BaseRecipe.Recipe is { CanSetQuality: false };
            bool aboveLowest = cannotSet && recipeQuality is not null && recipeQuality.Level > lowest.Level;

            ShowsRecipeQualityRow = !HasRecipeError && recipeQuality is not null && (enabledQualityCount > 1 || aboveLowest);
            RecipeQualityName = recipeQuality?.FriendlyName ?? "";
            RecipeQualityIcon = recipeQuality?.Icon;
            RecipeQualitySentence = $"This recipe can only be crafted at {lowest.FriendlyName} quality.";
            RecipeQualityNote = aboveLowest ? null : cannotSet ? RecipeQualitySentence : "Set when the node is added.";
            RecipeQualityHelp = RecipeQualityNote ?? RecipeQualitySentence;
            ShowsRecipeQualityWarning = ShowsRecipeQualityRow && aboveLowest;
            ShowsRecipeQualityGroup = ShowsRecipeQualityRow || ShowsRecipeQualityWarning;
            SwitchQualityLabel = $"Switch to {lowest.FriendlyName} Quality";
            SwitchQualityHelp = $"Replaces this node with a {lowest.FriendlyName} quality copy. Its settings stay; links for items the copy doesn\u2019t make are removed.";
            foreach (string name in new[] { nameof(ShowsRecipeQualityRow), nameof(ShowsRecipeQualityGroup), nameof(RecipeQualityName), nameof(RecipeQualityIcon), nameof(RecipeQualityNote),
                nameof(RecipeQualityHelp), nameof(ShowsRecipeQualityWarning), nameof(RecipeQualitySentence), nameof(SwitchQualityLabel), nameof(SwitchQualityContent), nameof(SwitchQualityHelp) })
                OnPropertyChanged(name);
        }

        public void SwitchToLowestQuality() {
            controller.SwitchToLowestQuality();
            viewer.Graph.UpdateNodeValues();
        }

        public void PickQuality(PickGridItem item) {
            if (item.Key is not IQuality quality || quality == node.SelectedAssembler.Quality)
                return;
            controller.SetAssembler(new AssemblerQualityPair(node.SelectedAssembler.Assembler, quality));
            viewer.Graph.DefaultAssemblerQuality = quality;
            viewer.Graph.UpdateNodeValues();
            Refresh();
            requestRedraw?.Invoke();
        }

        private static int IndexOf(IReadOnlyList<PickGridItem> items, PickGridItem item) {
            for (int i = 0; i < items.Count; i++)
                if (items[i] == item)
                    return i;
            return -1;
        }

        partial void OnIsFixedRateChanged(bool value) {
            if (suppressWrites)
                return;
            if (value && node.DesiredSetValue != AssemblerCount)
                controller.SetDesiredSetValue(AssemblerCount);
            RateType updated = value ? RateType.Manual : RateType.Auto;
            if (node.RateType != updated)
                controller.SetRateType(updated);
            viewer.Graph.UpdateNodeValues();
            RefreshComputed();
            requestRedraw?.Invoke();
        }

        partial void OnAssemblerCountChanged(double value) {
            if (suppressWrites || node.DesiredSetValue == value)
                return;
            controller.SetDesiredSetValue(value);
            viewer.Graph.UpdateNodeValues();
            RefreshComputed();
            requestRedraw?.Invoke();
        }

        partial void OnLowPriorityChanged(bool value) {
            if (suppressWrites)
                return;
            controller.SetPriority(value);
            viewer.Graph.UpdateNodeValues();
            requestRedraw?.Invoke();
        }

        partial void OnIsKeyNodeChanged(bool value) {
            if (suppressWrites)
                return;
            controller.SetKeyNode(value);
            suppressWrites = true;
            KeyNodeTitle = node.KeyNodeTitle;
            suppressWrites = false;
            requestRedraw?.Invoke();
        }

        partial void OnKeyNodeTitleChanged(string value) {
            if (suppressWrites)
                return;
            controller.SetKeyNodeTitle(value ?? "");
            requestRedraw?.Invoke();
        }

        partial void OnAvgNeighboursChanged(double value) {
            if (suppressWrites || node.NeighbourCount == value)
                return;
            controller.SetNeighbourCount(value);
            viewer.Graph.UpdateNodeValues();
            RefreshComputed();
            requestRedraw?.Invoke();
        }

        partial void OnExtraProductivityPercentChanged(double value) {
            double bonus = value / 100;
            if (suppressWrites || node.ExtraProductivity == bonus)
                return;
            controller.SetExtraProductivityBonus(bonus);
            viewer.Graph.UpdateNodeValues();
            RefreshComputed();
            requestRedraw?.Invoke();
        }

        public void PickAssembler(PickGridItem item) {
            if (item.Key is not IAssembler assembler || assembler == node.SelectedAssembler.Assembler)
                return;
            controller.SetAssembler(new AssemblerQualityPair(assembler, node.SelectedAssembler.Quality));
            viewer.Graph.UpdateNodeValues();
            Refresh();
            requestRedraw?.Invoke();
        }

        public void PickFuel(PickGridItem item) {
            if (item.Key is not IItem fuel)
                return;
            controller.SetFuel(fuel);
            viewer.Graph.UpdateNodeValues();
            Refresh();
            requestRedraw?.Invoke();
        }

        private IReadOnlyList<PickGridItem> BuildAssemblerOptions() {
            if (node.BaseRecipe is not { Recipe: IRecipe recipe })
                return [];
            IQuality quality = node.SelectedAssembler.Quality;
            IAssembler selected = node.SelectedAssembler.Assembler;
            return [.. recipe.Assemblers.Where(a => a.Enabled).Select(assembler => BuildItem(
                assembler, new AssemblerQualityPair(assembler, quality).Icon,
                isSelected: assembler == selected,
                isAvailable: assembler.Available, isMissing: assembler.IsMissing))];
        }

        private IReadOnlyList<PickGridItem> BuildFuelOptions() {
            IAssembler assembler = node.SelectedAssembler.Assembler;
            IItem? selected = node.Fuel;
            return [.. assembler.Fuels
                .Where(f => f.ProductionRecipes.Any(r => r.Enabled && r.Assemblers.Any(a => a.Enabled)))
                .Select(fuel => BuildItem(fuel, fuel.Icon, isSelected: fuel == selected,
                    isAvailable: fuel.Available && fuel.ProductionRecipes.Any(r => r.Available && r.Assemblers.Any(a => a.Available)),
                    isMissing: fuel.IsMissing))];
        }

        private PickGridItem BuildItem(IDataObjectBase dataObject, SKBitmap? icon, bool isSelected, bool isAvailable, bool isMissing = false) =>
            new(dataObject, dataObject.FriendlyName, "", icon is null ? null : IconBaker.GetOrBake(iconCache, icon, PickIconSize), isSelected, isAvailable, isMissing);

        private string BuildStats() {
            EntityType entityType = node.SelectedAssembler.Assembler.EntityType;
            if (entityType == EntityType.Generator)
                return BuildGeneratorStats();
            if (entityType is not (EntityType.Assembler or EntityType.Miner or EntityType.OffshorePump))
                return "";

            string speed = node.GetSpeedMultiplier().ToString("P0", DisplayCulture.Format);
            string productivity = node.GetProductivityMultiplier().ToString("P0", DisplayCulture.Format);
            string pollution = (node.GetAssemblerPollutionProduction() * 60).ToString("0.##", DisplayCulture.Format);
            return $"Speed {speed} · Prod {productivity} · Pollution {pollution}/m";
        }

        private string BuildGeneratorStats() {
            double minTemp = node.GetGeneratorMinimumTemperature();
            double maxTemp = node.GetGeneratorMaximumTemperature();
            double operationalTemp = node.SelectedAssembler.Assembler.OperationTemperature;
            double effectivity = node.GetGeneratorEffectivity();

            string range = double.IsInfinity(maxTemp)
                ? $"min {Math.Round(minTemp, 1).ToString("0.#", DisplayCulture.Format)}°c  (optimal: {Math.Round(operationalTemp, 1).ToString("0.#", DisplayCulture.Format)}°c)"
                : $"{Math.Round(minTemp, 1).ToString("0.#", DisplayCulture.Format)}-{Math.Round(maxTemp, 1).ToString("0.#", DisplayCulture.Format)}°c  (optimal: {Math.Round(operationalTemp, 1).ToString("0.#", DisplayCulture.Format)}°c)";
            string production = GraphicsStuff.DoubleToEnergy(node.GetGeneratorElectricalProduction(), "W");
            return $"{range} · Effectivity {effectivity.ToString("P0", DisplayCulture.Format)} · {production}";
        }
    }
}
