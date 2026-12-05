using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using Foreman.Models.Research;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace Foreman.Serialization {
    /// <summary>Maps STJ wire models ↔ <see cref="ProductionGraphSaveDocument"/>.</summary>
    internal static class GraphSaveWireMapper {
        public static ProductionGraphWire FromDocument(ProductionGraphSaveDocument document) => new() {
            Version = document.Version,
            Object = GraphSaveFormat.GraphObject,
            EnableExtraProductivityForNonMiners = document.Solver?.EnableExtraProductivityForNonMiners ?? false,
            DefaultNodeDirection = (int)(document.Solver?.DefaultNodeDirection ?? NodeDirection.Up),
            Solver_PullOutputNodes = document.Solver?.PullOutputNodes ?? false,
            Solver_PullOutputNodesPower = document.Solver?.PullOutputNodesPower ?? 1,
            Solver_LowPriorityPower = document.Solver?.LowPriorityPower ?? 2,
            MaxQualitySteps = document.Solver?.MaxQualitySteps ?? 0,
            DefaultQuality = document.Solver?.DefaultQualityName ?? "normal",
            IncludedItems = [.. document.IncludedItems],
            IncludedRecipes = [.. document.IncludedRecipes.Select(FromRecipeShort)],
            IncludedPlantProcesses = [.. document.IncludedPlantProcesses.Select(FromPlantShort)],
            IncludedAssemblers = [.. document.IncludedAssemblers],
            IncludedModules = [.. document.IncludedModules],
            IncludedBeacons = [.. document.IncludedBeacons],
            IncludedQualities = [.. document.IncludedQualities.Select(q => new QualityEntryWire { Key = q.Key, Value = q.Value })],
            Networks = document.Networks.Count == 0 ? null : [.. document.Networks.Select(FromNetwork)],
            Nodes = [.. document.Nodes.Select(FromNode)],
            NodeLinks = [.. document.Links.Select(FromLink)],
            Research = document.Research is null ? null : FromResearch(document.Research),
            DefaultBelt = document.DefaultBeltName,
            DefaultInserter = document.DefaultInserterName,
            DefaultPump = document.DefaultPumpName,
            DefaultFluidTransport = document.DefaultFluidTransport?.ToString()
        };

        public static GraphViewerWire FromDocument(GraphViewerSaveDocument document) {
            var wire = new GraphViewerWire {
                Version = document.Version,
                Object = GraphSaveFormat.ViewerObject,
                SavedPresetName = document.SavedPresetName,
                IncludedMods = [.. document.IncludedMods.Select(m => m.Key + "|" + m.Value)],
                ProductionGraph = FromDocument(document.ProductionGraph)
            };
            if (document.Ui is not null)
                ApplyUi(wire, document.Ui);
            if (document.Annotations.Count > 0) {
                wire.Annotations = [.. document.Annotations];
                wire.AnnotationDpi = document.AnnotationDpi;
            }
            return wire;
        }

        public static NodeCopyOptionsWire FromDocument(NodeCopyOptionsSaveDocument document) {
            var wire = new NodeCopyOptionsWire {
                Version = document.Version,
                Object = GraphSaveFormat.NodeCopyObject,
                Assembler = document.AssemblerName,
                AssemblerQuality = document.AssemblerQualityName,
                Neighbours = document.NeighbourCount,
                ExtraProductivity = document.ExtraProductivityBonus,
                AModules = [.. document.AssemblerModules.Select(FromModule)],
                BModules = [.. document.BeaconModules.Select(FromModule)],
                Fuel = document.FuelName
            };
            if (document.BeaconName is not null && document.BeaconQualityName is not null) {
                wire.Beacon = document.BeaconName;
                wire.BeaconQuality = document.BeaconQualityName;
                wire.BeaconCount = document.BeaconCount;
                wire.BeaconsPA = document.BeaconsPerAssembler;
                wire.BeaconsC = document.BeaconsConst;
            }
            return wire;
        }

        public static KeyNodeClipboardWire FromDocument(KeyNodeClipboardSaveData document) => new() {
            Item1 = document.KeyNode,
            Item2 = document.Title
        };

        public static ProductionGraphSaveDocument ToProductionGraphDocument(ProductionGraphWire wire) => new() {
            Version = wire.Version,
            IncludedItems = wire.IncludedItems ?? [],
            IncludedQualities = [.. (wire.IncludedQualities ?? []).Select(q => new KeyValuePair<string, int>(q.Key ?? "", q.Value))],
            IncludedRecipes = [.. (wire.IncludedRecipes ?? []).Select(ToRecipeShort)],
            IncludedPlantProcesses = [.. (wire.IncludedPlantProcesses ?? []).Select(ToPlantShort)],
            IncludedAssemblers = wire.IncludedAssemblers ?? [],
            IncludedModules = wire.IncludedModules ?? [],
            IncludedBeacons = wire.IncludedBeacons ?? [],
            Solver = ToSolver(wire),
            Research = wire.Research is null ? null : ToResearch(wire.Research),
            DefaultBeltName = wire.DefaultBelt,
            DefaultInserterName = wire.DefaultInserter,
            DefaultPumpName = wire.DefaultPump,
            DefaultFluidTransport = ParseTransport(wire.DefaultFluidTransport),
            Networks = [.. (wire.Networks ?? []).Select(ToNetwork).OfType<NetworkSaveData>()],
            Nodes = [.. (wire.Nodes ?? []).Select(ToNode).OfType<GraphNodeSaveData>()],
            Links = [.. (wire.NodeLinks ?? []).Select(ToLink)]
        };

        public static GraphViewerSaveDocument ToViewerDocument(GraphViewerWire wire) {
            return wire.ProductionGraph is null
                ? throw new InvalidOperationException("Viewer save is missing ProductionGraph.")
                : new GraphViewerSaveDocument {
                    Version = wire.Version,
                    SavedPresetName = wire.SavedPresetName,
                    IncludedMods = ParseModList(wire.IncludedMods),
                    ProductionGraph = ToProductionGraphDocument(wire.ProductionGraph),
                    //ViewOffset is the one field ApplyUi always sets whenever the source document had a
                    //non-null Ui (reference FromDocument(GraphViewerSaveDocument) above); every other field
                    //already carries its own harmless wire-model default, so a genuinely Ui-less document
                    //(a bare graph fragment) would otherwise silently gain a phantom all-defaults Ui on
                    //read, which reads as "everything explicitly disabled" once a caller applies its
                    //(empty) enabled-name lists onto a live DataCache.
                    Ui = wire.ViewOffset is not null ? ToViewerUi(wire) : null,
                    Annotations = wire.Annotations ?? [],
                    AnnotationDpi = wire.AnnotationDpi ?? 96
                };
        }

        public static NodeCopyOptionsSaveDocument? ToNodeCopyOptionsDocument(NodeCopyOptionsWire wire) {
            return wire.Version != GraphSaveFormat.SaveFormatVersion
                || wire.Object != GraphSaveFormat.NodeCopyObject
                || string.IsNullOrEmpty(wire.Assembler)
                || string.IsNullOrEmpty(wire.AssemblerQuality)
                ? null
                : new NodeCopyOptionsSaveDocument {
                    Version = GraphSaveFormat.SaveFormatVersion,
                    AssemblerName = wire.Assembler,
                    AssemblerQualityName = wire.AssemblerQuality,
                    NeighbourCount = wire.Neighbours,
                    ExtraProductivityBonus = wire.ExtraProductivity,
                    AssemblerModules = [.. (wire.AModules ?? []).Select(ToModuleSave)],
                    BeaconModules = [.. (wire.BModules ?? []).Select(ToModuleSave)],
                    FuelName = wire.Fuel,
                    BeaconName = wire.Beacon,
                    BeaconQualityName = wire.BeaconQuality,
                    BeaconCount = wire.BeaconCount,
                    BeaconsPerAssembler = wire.BeaconsPA,
                    BeaconsConst = wire.BeaconsC
                };
        }

        public static KeyNodeClipboardSaveData? ToKeyNodeClipboard(KeyNodeClipboardWire wire) =>
            wire.Item2 is string title ? new KeyNodeClipboardSaveData(wire.Item1, title) : null;

        private static void ApplyUi(GraphViewerWire wire, GraphViewerUiSaveData ui) {
            wire.Unit = (int)ui.Unit;
            wire.ViewOffset = string.Format(CultureInfo.InvariantCulture, "{0}, {1}", ui.ViewOffset.X, ui.ViewOffset.Y);
            wire.ViewScale = ui.ViewScale;
            wire.ExtraProdForNonMiners = ui.ExtraProdForNonMiners;
            wire.AssemblerSelectorStyle = (int)ui.AssemblerSelectorStyle;
            wire.ModuleSelectorStyle = (int)ui.ModuleSelectorStyle;
            wire.FuelPriorityList = [.. ui.FuelPriorityList];
            wire.EnabledRecipes = [.. ui.EnabledRecipes];
            wire.EnabledAssemblers = [.. ui.EnabledAssemblers];
            wire.EnabledModules = [.. ui.EnabledModules];
            wire.EnabledBeacons = [.. ui.EnabledBeacons];
        }

        private static GraphViewerUiSaveData ToViewerUi(GraphViewerWire wire) => new() {
            Unit = (ProductionGraph.RateUnit)wire.Unit,
            ViewOffset = ParsePoint(wire.ViewOffset),
            ViewScale = wire.ViewScale,
            ExtraProdForNonMiners = wire.ExtraProdForNonMiners,
            AssemblerSelectorStyle = (AssemblerSelector.Style)wire.AssemblerSelectorStyle,
            ModuleSelectorStyle = (ModuleSelector.Style)wire.ModuleSelectorStyle,
            FuelPriorityList = wire.FuelPriorityList ?? [],
            EnabledRecipes = wire.EnabledRecipes ?? [],
            EnabledAssemblers = wire.EnabledAssemblers ?? [],
            EnabledModules = wire.EnabledModules ?? [],
            EnabledBeacons = wire.EnabledBeacons ?? []
        };

        private static ResearchWire FromResearch(ResearchSaveData research) => new() {
            SaveName = research.SaveName,
            SavePath = research.SavePath,
            TicksPlayed = research.TicksPlayed,
            SyncedAtUtc = research.SyncedAtUtc?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            Values = research.Values.ToDictionary(),
            SyncedValues = research.SyncedValues.ToDictionary(),
            RecipeProductivity = research.RecipeProductivity.ToDictionary(),
            SyncedRecipeProductivity = research.SyncedRecipeProductivity.ToDictionary(),
            Technologies = [.. research.Technologies.Select(t => new ResearchTechnologyWire {
                Name = t.Name,
                Researched = t.Researched,
                LevelsDone = t.LevelsDone,
                MinLevel = t.MinLevel,
                MaxLevel = t.MaxLevel
            })]
        };

        private static ResearchSaveData ToResearch(ResearchWire wire) => new() {
            SaveName = wire.SaveName,
            SavePath = wire.SavePath,
            TicksPlayed = wire.TicksPlayed,
            SyncedAtUtc = DateTime.TryParse(wire.SyncedAtUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTime syncedAt) ? syncedAt : null,
            Values = wire.Values ?? [],
            SyncedValues = wire.SyncedValues ?? [],
            RecipeProductivity = wire.RecipeProductivity ?? [],
            SyncedRecipeProductivity = wire.SyncedRecipeProductivity ?? [],
            Technologies = [.. (wire.Technologies ?? []).Select(t => new ResearchTechnology(t.Name ?? "", t.Researched, t.LevelsDone, t.MinLevel, t.MaxLevel))]
        };

        private static ProductionGraphSolverSaveData ToSolver(ProductionGraphWire wire) => new() {
            EnableExtraProductivityForNonMiners = wire.EnableExtraProductivityForNonMiners,
            DefaultNodeDirection = (NodeDirection)wire.DefaultNodeDirection,
            PullOutputNodes = wire.Solver_PullOutputNodes,
            PullOutputNodesPower = wire.Solver_PullOutputNodesPower,
            LowPriorityPower = wire.Solver_LowPriorityPower,
            MaxQualitySteps = wire.MaxQualitySteps,
            DefaultQualityName = wire.DefaultQuality ?? "normal"
        };

        private static NetworkWire FromNetwork(NetworkSaveData network) => new() {
            Id = network.Id,
            Kind = network.Kind.ToString(),
            Name = network.Name,
            RoundTripSeconds = network.RoundTripSeconds,
            FlightDistanceTiles = network.FlightDistanceTiles,
            FixedTrains = network.FixedTrains,
            FixedRobots = network.FixedRobots,
            Locomotives = network.Locomotives == 1 ? null : network.Locomotives,
            Wagons = network.Wagons == 4 ? null : network.Wagons
        };

        private static NetworkSaveData? ToNetwork(NetworkWire wire) =>
            Enum.TryParse(wire.Kind, out NetworkKind kind) && Enum.IsDefined(kind)
                ? new NetworkSaveData(wire.Id, kind, wire.Name ?? "", wire.RoundTripSeconds, wire.FlightDistanceTiles, wire.FixedTrains, wire.FixedRobots, wire.Locomotives ?? 1, wire.Wagons ?? 4)
                : null;

        private static RecipeNodeSaveData ToRecipe(NodeWire wire, Point location, RateType rateType, NodeDirection direction) => new() {
            NodeId = wire.NodeID,
            Location = location,
            RateType = rateType,
            DesiredSetValue = wire.DesiredSetValue,
            Direction = direction,
            KeyNodeTitle = wire.KeyNode,
            RecipeId = wire.RecipeID,
            RecipeQualityName = wire.RecipeQuality ?? "normal",
            NeighbourCount = wire.Neighbours,
            ExtraProductivityBonus = wire.ExtraProductivity,
            LowPriority = wire.LowPriority != 0,
            Inputs = (wire.Inputs ?? []).ToDictionary(p => p.Key, p => new InputLogisticsSaveData(p.Value?.Inserter, p.Value?.FixedInserters)),
            AssemblerName = wire.Assembler ?? "",
            AssemblerQualityName = wire.AssemblerQuality ?? "normal",
            AssemblerModules = [.. (wire.AssemblerModules ?? []).Select(ToModuleSave)],
            FuelName = wire.Fuel,
            BurntResultName = wire.Burnt,
            BeaconName = wire.Beacon,
            BeaconQualityName = wire.BeaconQuality,
            BeaconModules = [.. (wire.BeaconModules ?? []).Select(ToModuleSave)],
            BeaconCount = wire.BeaconCount,
            BeaconsPerAssembler = wire.BeaconsPerAssembler,
            BeaconsConst = wire.BeaconsConst
        };

        private static GraphNodeSaveData? ToNode(NodeWire wire) {
            Point location = ParsePoint(wire.Location);
            var rateType = (RateType)wire.RateType;
            var direction = (NodeDirection)wire.Direction;
            string? keyNode = wire.KeyNode;

            return (NodeType)wire.NodeType switch {
                NodeType.Consumer => new ConsumerNodeSaveData {
                    NodeId = wire.NodeID,
                    Location = location,
                    RateType = rateType,
                    DesiredSetValue = wire.DesiredSetValue,
                    Direction = direction,
                    KeyNodeTitle = keyNode,
                    ItemName = wire.Item ?? "ItemNameError",
                    QualityName = wire.BaseQuality ?? "QualityError"
                },
                NodeType.Supplier => new SupplierNodeSaveData {
                    NodeId = wire.NodeID,
                    Location = location,
                    RateType = rateType,
                    DesiredSetValue = wire.DesiredSetValue,
                    Direction = direction,
                    KeyNodeTitle = keyNode,
                    ItemName = wire.Item ?? "ItemNameError",
                    QualityName = wire.BaseQuality ?? "QualityError",
                    DesiredRatePerSec = wire.DesiredRate
                },
                NodeType.Passthrough => new PassthroughNodeSaveData {
                    NodeId = wire.NodeID,
                    Location = location,
                    RateType = rateType,
                    DesiredSetValue = wire.DesiredSetValue,
                    Direction = direction,
                    KeyNodeTitle = keyNode,
                    ItemName = wire.Item ?? "ItemNameError",
                    QualityName = wire.BaseQuality ?? "QualityError",
                    DesiredRatePerSec = wire.DesiredRate,
                    SimpleDraw = wire.SDraw
                },
                NodeType.Spoil => new SpoilNodeSaveData {
                    NodeId = wire.NodeID,
                    Location = location,
                    RateType = rateType,
                    DesiredSetValue = wire.DesiredSetValue,
                    Direction = direction,
                    KeyNodeTitle = keyNode,
                    InputItemName = wire.InputItem ?? "ItemNameError",
                    OutputItemName = wire.OutputItem ?? "ItemNameError",
                    QualityName = wire.BaseQuality ?? "QualityError"
                },
                NodeType.Plant => new PlantNodeSaveData {
                    NodeId = wire.NodeID,
                    Location = location,
                    RateType = rateType,
                    DesiredSetValue = wire.DesiredSetValue,
                    Direction = direction,
                    KeyNodeTitle = keyNode,
                    PlantProcessId = wire.PlantProcessID,
                    QualityName = wire.BaseQuality ?? "QualityError",
                    AssemblerName = wire.Assembler,
                    AssemblerQualityName = wire.AssemblerQuality,
                    AssemblerModules = [.. (wire.AssemblerModules ?? []).Select(ToModuleSave)]
                },
                NodeType.Recipe => ToRecipe(wire, location, rateType, direction),
                NodeType.RocketSilo => new RocketSiloNodeSaveData(ToRecipe(wire, location, rateType, direction)) {
                    Cargo = [.. (wire.Cargo ?? []).Select(c => new CargoSaveData(c.Item ?? "ItemNameError", c.Quality ?? "QualityError", (RateType)c.RateType, c.DesiredPerSec))],
                    LaunchSeconds = wire.LaunchSeconds
                },
                NodeType.Network => new NetworkNodeSaveData {
                    NodeId = wire.NodeID,
                    Location = location,
                    RateType = rateType,
                    DesiredSetValue = wire.DesiredSetValue,
                    Direction = direction,
                    KeyNodeTitle = keyNode,
                    NetworkId = wire.NetworkId ?? -1,
                    StationInserterName = wire.StationInserter,
                    InsertersPerWagon = wire.InsertersPerWagon ?? 12,
                    StationPumpName = wire.StationPump,
                    PumpsPerWagon = wire.PumpsPerWagon ?? 3
                },
                _ => null
            };
        }

        private static NodeWire FromNode(GraphNodeSaveData node) {
            var wire = new NodeWire {
                NodeID = node.NodeId,
                Location = string.Format(CultureInfo.InvariantCulture, "{0}, {1}", node.Location.X, node.Location.Y),
                NodeType = (int)node.NodeType,
                RateType = (int)node.RateType,
                Direction = (int)node.Direction
            };
            if (node.RateType == RateType.Manual && node.DesiredSetValue is not null)
                wire.DesiredSetValue = node.DesiredSetValue;
            if (node.KeyNodeTitle is not null)
                wire.KeyNode = node.KeyNodeTitle;

            switch (node) {
                case RecipeNodeSaveData recipe:
                    wire.RecipeID = recipe.RecipeId;
                    wire.RecipeQuality = recipe.RecipeQualityName;
                    wire.Neighbours = recipe.NeighbourCount;
                    wire.ExtraProductivity = recipe.ExtraProductivityBonus;
                    if (recipe.LowPriority)
                        wire.LowPriority = 1;
                    if (recipe.Inputs.Count > 0)
                        wire.Inputs = recipe.Inputs.ToDictionary(p => p.Key, p => new InputLogisticsWire { Inserter = p.Value.InserterName, FixedInserters = p.Value.FixedInserters });
                    wire.Assembler = recipe.AssemblerName;
                    wire.AssemblerQuality = recipe.AssemblerQualityName;
                    wire.AssemblerModules = [.. recipe.AssemblerModules.Select(FromModule)];
                    wire.Fuel = recipe.FuelName;
                    wire.Burnt = recipe.BurntResultName;
                    if (recipe.BeaconName is not null && recipe.BeaconQualityName is not null) {
                        wire.Beacon = recipe.BeaconName;
                        wire.BeaconQuality = recipe.BeaconQualityName;
                        wire.BeaconModules = [.. recipe.BeaconModules.Select(FromModule)];
                        wire.BeaconCount = recipe.BeaconCount;
                        wire.BeaconsPerAssembler = recipe.BeaconsPerAssembler;
                        wire.BeaconsConst = recipe.BeaconsConst;
                    }
                    if (recipe is RocketSiloNodeSaveData silo) {
                        if (silo.Cargo.Count > 0)
                            wire.Cargo = [.. silo.Cargo.Select(c => new CargoWire { Item = c.ItemName, Quality = c.QualityName, RateType = (int)c.RateType, DesiredPerSec = c.DesiredPerSec })];
                        wire.LaunchSeconds = silo.LaunchSeconds;
                    }
                    break;
                case NetworkNodeSaveData network:
                    wire.NetworkId = network.NetworkId;
                    wire.StationInserter = network.StationInserterName;
                    wire.InsertersPerWagon = network.InsertersPerWagon == 12 ? null : network.InsertersPerWagon;
                    wire.StationPump = network.StationPumpName;
                    wire.PumpsPerWagon = network.PumpsPerWagon == 3 ? null : network.PumpsPerWagon;
                    break;
                case PlantNodeSaveData plant:
                    wire.PlantProcessID = plant.PlantProcessId;
                    wire.BaseQuality = plant.QualityName;
                    if (plant.AssemblerName is not null && plant.AssemblerQualityName is not null) {
                        wire.Assembler = plant.AssemblerName;
                        wire.AssemblerQuality = plant.AssemblerQualityName;
                        wire.AssemblerModules = [.. plant.AssemblerModules.Select(FromModule)];
                    }
                    break;
                case ConsumerNodeSaveData consumer:
                    wire.Item = consumer.ItemName;
                    wire.BaseQuality = consumer.QualityName;
                    break;
                case SupplierNodeSaveData supplier:
                    wire.Item = supplier.ItemName;
                    wire.BaseQuality = supplier.QualityName;
                    if (supplier.DesiredRatePerSec is not null)
                        wire.DesiredRate = supplier.DesiredRatePerSec;
                    break;
                case PassthroughNodeSaveData passthrough:
                    wire.Item = passthrough.ItemName;
                    wire.BaseQuality = passthrough.QualityName;
                    if (passthrough.DesiredRatePerSec is not null)
                        wire.DesiredRate = passthrough.DesiredRatePerSec;
                    wire.SDraw = passthrough.SimpleDraw;
                    break;
                case SpoilNodeSaveData spoil:
                    wire.InputItem = spoil.InputItemName;
                    wire.OutputItem = spoil.OutputItemName;
                    wire.BaseQuality = spoil.QualityName;
                    break;
            }
            return wire;
        }

        private static GraphLinkWire FromLink(GraphLinkSaveData link) => new() {
            SupplierID = link.SupplierId,
            ConsumerID = link.ConsumerId,
            Item = link.ItemName,
            Quality = link.QualityName,
            Routing = link.Routing?.ToString(),
            Waypoints = [.. link.Waypoints.Select(p => new[] { p.X, p.Y })],
            Transport = link.Transport?.ToString(),
            Belt = link.BeltName,
            Pump = link.PumpName,
            OwnBelt = link.OwnBelt,
            Stacked = link.Stacked,
            FixedLanes = link.FixedLanes,
            FixedPumps = link.FixedPumps
        };

        private static TransportKind? ParseTransport(string? name) =>
            Enum.TryParse(name, out TransportKind kind) && Enum.IsDefined(kind) ? kind : null;

        private static GraphLinkSaveData ToLink(GraphLinkWire wire) => new(
            wire.SupplierID,
            wire.ConsumerID,
            wire.Item ?? "ItemNameError",
            wire.Quality ?? "QualityError") {
            Routing = Enum.TryParse(wire.Routing, out LinkRouting routing) && Enum.IsDefined(routing) ? routing : null,
            Waypoints = [.. (wire.Waypoints ?? []).Where(p => p.Length == 2).Select(p => new Point(p[0], p[1]))],
            Transport = ParseTransport(wire.Transport),
            BeltName = wire.Belt,
            PumpName = wire.Pump,
            OwnBelt = wire.OwnBelt,
            Stacked = wire.Stacked,
            FixedLanes = wire.FixedLanes,
            FixedPumps = wire.FixedPumps
        };

        private static ModuleQualityWire FromModule(ModuleQualitySaveData module) => new() {
            Name = module.ModuleName,
            Quality = module.QualityName
        };

        private static ModuleQualitySaveData ToModuleSave(ModuleQualityWire wire) =>
            new(wire.Name ?? "", wire.Quality ?? "");

        private static RecipeShortWire FromRecipeShort(RecipeShort recipe) => new() {
            Name = recipe.Name,
            RecipeID = recipe.RecipeID,
            isMissing = recipe.isMissing,
            Ingredients = recipe.Ingredients.ToDictionary(),
            Products = recipe.Products.ToDictionary()
        };

        private static RecipeShort ToRecipeShort(RecipeShortWire wire) => new(
            wire.Name ?? "<JSON ERROR>",
            wire.RecipeID,
            wire.isMissing,
            (wire.Ingredients ?? []).ToDictionary(),
            (wire.Products ?? []).ToDictionary());

        private static PlantShort ToPlantShort(PlantShortWire wire) => new(
            wire.Name ?? "JSON ERROR",
            wire.PlantID,
            wire.isMissing,
            (wire.Products ?? []).ToDictionary());

        private static PlantShortWire FromPlantShort(PlantShort plant) => new() {
            Name = plant.Name,
            PlantID = plant.PlantID,
            isMissing = plant.isMissing,
            Products = plant.Products.ToDictionary()
        };

        private static Dictionary<string, string> ParseModList(List<string>? entries) {
            Dictionary<string, string> modSet = [];
            foreach (string entry in entries ?? []) {
                string[] mod = entry.Split('|');
                if (mod.Length >= 2)
                    modSet[mod[0]] = mod[1];
            }
            return modSet;
        }

        private static Point ParsePoint(string? locationString) {
            string[] parts = locationString?.Split(',') ?? [];
            return parts.Length >= 2 && int.TryParse(parts[0].Trim(), out int x) && int.TryParse(parts[1].Trim(), out int y)
                ? new Point(x, y)
                : Point.Empty;
        }

    }
}
