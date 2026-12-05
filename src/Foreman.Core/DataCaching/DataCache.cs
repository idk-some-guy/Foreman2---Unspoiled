using Foreman.DataCaching.DataTypes;
using Foreman.DataCaching.Loading;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Foreman.DataCaching {
    /// <summary>Loaded Factorio preset data (items, recipes, technologies, entities).</summary>
    public class DataCache {
        private readonly DataCacheStore _store;
        private readonly DataCacheImportHandlers _import;

        public string? PresetName { get; private set; }
        public int Version { get; private set; }
        public FactorioGameVersion? GameVersion { get; private set; }
        public bool HasLogisticsData => Version >= 2;
        public bool HasNetworkData => Version >= 3;

        public IEnumerable<IGroup> AvailableGroups => _store.Groups.Values.Where(g => g.Available);
        public IEnumerable<ISubgroup> AvailableSubgroups => _store.Subgroups.Values.Where(g => g.Available);
        public IEnumerable<IQuality> AvailableQualities => _store.Qualities.Values.Where(g => g.Available);
        public IEnumerable<IItem> AvailableItems => _store.Items.Values.Where(g => g.Available);
        public IEnumerable<IRecipe> AvailableRecipes => _store.Recipes.Values.Where(g => g.Available);
        public IEnumerable<IPlantProcess> AvailablePlantProcesses => _store.PlantProcesses.Values.Where(g => g.Available);

        public IReadOnlyDictionary<string, string> IncludedMods => _store.IncludedMods;
        public IReadOnlyDictionary<string, ITechnology> Technologies => _store.Technologies;
        public IReadOnlyDictionary<string, IGroup> Groups => _store.Groups;
        public IReadOnlyDictionary<string, ISubgroup> Subgroups => _store.Subgroups;
        public IReadOnlyDictionary<string, IQuality> Qualities => _store.Qualities;
        public IReadOnlyDictionary<string, IItem> Items => _store.Items;
        public IReadOnlyDictionary<string, IRecipe> Recipes => _store.Recipes;
        public IReadOnlyDictionary<string, IPlantProcess> PlantProcesses => _store.PlantProcesses;
        public IReadOnlyDictionary<string, IAssembler> Assemblers => _store.Assemblers;
        public IReadOnlyDictionary<string, IModule> Modules => _store.Modules;
        public IReadOnlyDictionary<string, IBeacon> Beacons => _store.Beacons;
        public IReadOnlyDictionary<string, IBelt> Belts => _store.Belts;
        public IReadOnlyDictionary<string, IInserter> Inserters => _store.Inserters;
        public IReadOnlyDictionary<string, IPump> Pumps => _store.Pumps;
        public IReadOnlyDictionary<string, IRocketSilo> RocketSilos => _store.RocketSilos;
        public IReadOnlyDictionary<string, IRobot> Robots => _store.Robots;
        public IReadOnlyDictionary<string, IRoboport> Roboports => _store.Roboports;
        public IReadOnlyDictionary<string, ICargoWagon> CargoWagons => _store.CargoWagons;
        public IReadOnlyDictionary<string, IFluidWagon> FluidWagons => _store.FluidWagons;
        public double? RocketLiftWeight => _store.RocketLiftWeight;
        public IRobot? LogisticRobot => _store.Robots.GetValueOrDefault("logistic-robot");
        public IRoboport? Roboport => _store.Roboports.GetValueOrDefault("roboport");
        public ICargoWagon? CargoWagon => _store.CargoWagons.GetValueOrDefault("cargo-wagon");
        public IFluidWagon? FluidWagon => _store.FluidWagons.GetValueOrDefault("fluid-wagon");

        public IRocketSilo? SiloFor(IRecipe recipe) => _store.RocketSilos.Values.FirstOrDefault(s => s.FixedRecipe == recipe.Name);
        public IReadOnlyList<IItem> SciencePacks => _store.SciencePacks;
        public IReadOnlyDictionary<IItem, ICollection<IItem>> SciencePackPrerequisites => _store.SciencePackPrerequisites;

        public IAssembler? PlayerAssembler => _store.PlayerAssembler;
        public IAssembler? RocketAssembler => _store.RocketAssembler;
        public ITechnology? StartingTech => _store.StartingTech;

        public ISubgroup? MissingSubgroup => _store.MissingSubgroup;
        public IReadOnlyDictionary<string, IQuality> MissingQualities => _store.MissingQualities;
        public IReadOnlyDictionary<string, IItem> MissingItems => _store.MissingItems;
        public IReadOnlyDictionary<string, IAssembler> MissingAssemblers => _store.MissingAssemblers;
        public IReadOnlyDictionary<string, IModule> MissingModules => _store.MissingModules;
        public IReadOnlyDictionary<string, IBeacon> MissingBeacons => _store.MissingBeacons;
        public IReadOnlyDictionary<RecipeShort, IRecipe> MissingRecipes => _store.MissingRecipes;
        public IReadOnlyDictionary<PlantShort, IPlantProcess> MissingPlantProcesses => _store.MissingPlantProcesses;

        public IQuality? DefaultQuality => _store.DefaultQuality;
        public uint QualityMaxChainLength => _store.QualityMaxChainLength;

        public static SKBitmap UnknownIcon => IconCache.UnknownIcon;
        public static SKBitmap? NoBeaconIcon {
            get {
                field ??= IconCache.GetIcon(Path.Combine("Graphics", "NoBeacon.png"), 64);
                return field;
            }
        }

        public DataCache(bool filterRecipes) {
            _store = new DataCacheStore(filterRecipes);
            _import = new DataCacheImportHandlers(this, _store);
            DataCacheBootstrap.GenerateForemanHelperObjects(this, _store);
            Clear();
        }

        //The two directory overrides are the same test-only seam PresetProcessor.GetPresetPath/PrepPreset
        //already take; every production call site omits them.
        public async Task LoadAllData(Preset preset, IProgress<KeyValuePair<int, string>> progress, bool loadIcons = true,
                string? userPresetsDirectoryOverride = null, string? bundlePresetsDirectoryOverride = null,
                CancellationToken cancellationToken = default) {
            try {
                await LoadAllDataCore(preset, progress, loadIcons, userPresetsDirectoryOverride, bundlePresetsDirectoryOverride, cancellationToken)
                    .ConfigureAwait(false);
            } catch (OperationCanceledException) {
                Clear();
                PresetName = null;
                Version = 0;
                GameVersion = null;
                throw;
            }
        }

        private async Task LoadAllDataCore(Preset preset, IProgress<KeyValuePair<int, string>> progress, bool loadIcons,
                string? userPresetsDirectoryOverride, string? bundlePresetsDirectoryOverride, CancellationToken ct) {
            ct.ThrowIfCancellationRequested();
            Clear();

            var session = new PresetLoadSession();
            PresetName = preset.Name;
            JsonObject jsonData = PresetProcessor.PrepPreset(preset, userPresetsDirectoryOverride, bundlePresetsDirectoryOverride);
            Version = PresetJson.GetInt32(jsonData, PresetExportFormat.VersionPropertyName) ?? 0;
            GameVersion = ReadGameVersion(jsonData);
            ct.ThrowIfCancellationRequested();

            if (loadIcons) {
                var iconEntries = PresetProcessor.GetPresetIconEntries(preset, userPresetsDirectoryOverride);
                ct.ThrowIfCancellationRequested();
                _store.IconCache = await IconCache.LoadIconCacheFromStore(iconEntries, progress, 90).ConfigureAwait(false);
            } else {
                _store.IconCache = [];
            }
            ct.ThrowIfCancellationRequested();

            await Task.Run(() => {
                progress.Report(new KeyValuePair<int, string>(90, "Processing Data..."));
                ct.ThrowIfCancellationRequested();

                var entityLoader = new EntityDataLoader(this, _store, session);
                var presetLoader = new PresetDataLoader(this, _store, session);
                presetLoader.LoadFromJson(jsonData, _store.IconCache);
                ct.ThrowIfCancellationRequested();
                entityLoader.LoadEntities(jsonData, _store.IconCache);
                if (HasLogisticsData)
                    new LogisticsDataLoader(this, _store).Load(jsonData, _store.IconCache);
                ct.ThrowIfCancellationRequested();
                entityLoader.LinkRecipesToCraftingCategoryMachines();
                presetLoader.LoadRocketLaunches(jsonData);
                entityLoader.LoadCharacter(
                    PresetJson.EnumerateArray(jsonData, "entities").FirstOrDefault(a => PresetJson.GetString(a, "name") == "character"));
                ct.ThrowIfCancellationRequested();

                if (_store.RocketAssembler is not null)
                    _store.Assemblers.Add(_store.RocketAssembler.Name, _store.RocketAssembler);

                PresetCraftingCompatibility.FinalizeRecipeCraftingLinks(_store, session);
                ct.ThrowIfCancellationRequested();
                new DataCachePostLoadProcessor(this, _store).RunAfterPresetParsed();
                ct.ThrowIfCancellationRequested();

                progress.Report(new KeyValuePair<int, string>(98, "Finalizing..."));
                progress.Report(new KeyValuePair<int, string>(100, "Done!"));
            }, ct).ConfigureAwait(false);
        }

        internal static FactorioGameVersion? ReadGameVersion(JsonObject jsonData) {
            string? baseVersion = null;
            foreach (JsonNode mod in PresetJson.EnumerateArray(jsonData, "mods"))
                if (PresetJson.GetString(mod, "name") == "base") {
                    baseVersion = PresetJson.GetString(mod, "version");
                    break;
                }
            return FactorioGameVersion.FromPreset(PresetJson.GetString(jsonData, "game_version"), baseVersion);
        }

        public void Clear() => DataCacheBootstrap.ClearLoadedData(_store);

        public void ProcessImportedItemsSet(IEnumerable<string> itemNames) =>
            _import.ProcessImportedItemsSet(itemNames);

        public Dictionary<string, IQuality?> ProcessImportedQualitiesSet(IEnumerable<KeyValuePair<string, int>> qualityPairs) =>
            _import.ProcessImportedQualitiesSet(qualityPairs);

        public void ProcessImportedAssemblersSet(IEnumerable<string> assemblerNames) =>
            _import.ProcessImportedAssemblersSet(assemblerNames);

        public void ProcessImportedModulesSet(IEnumerable<string> moduleNames) =>
            _import.ProcessImportedModulesSet(moduleNames);

        public void ProcessImportedBeaconsSet(IEnumerable<string> beaconNames) =>
            _import.ProcessImportedBeaconsSet(beaconNames);

        public Dictionary<long, IRecipe> ProcessImportedRecipesSet(IEnumerable<RecipeShort> recipeShorts) =>
            _import.ProcessImportedRecipesSet(recipeShorts);

        public Dictionary<long, IPlantProcess> ProcessImportedPlantProcessesSet(IEnumerable<PlantShort> plantShorts) =>
            _import.ProcessImportedPlantProcessesSet(plantShorts);
    }
}
