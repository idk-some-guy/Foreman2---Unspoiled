using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.Models.Research;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.Serialization {
    /// <summary>Maps live graph / viewer state to <see cref="ProductionGraphSaveDocument"/> (inverse of <see cref="GraphSaveLoader"/>).</summary>
    public static class GraphSaveWriter {
        public static ProductionGraphSaveDocument WriteProductionGraph(ProductionGraph graph) {
            (IReadOnlyCollection<BaseNode> includedNodes, IReadOnlyCollection<NodeLink> includedLinks, IReadOnlyCollection<Network> includedNetworks) = graph.GetFragmentForSerialization();
            GraphIncludedSetCollector included = new();
            included.CollectFromNodes(includedNodes, graph.DefaultAssemblerQuality);

            return new ProductionGraphSaveDocument {
                Version = GraphSaveFormat.SaveFormatVersion,
                IncludedItems = Sort(included.Items),
                IncludedQualities = SortQualities(included.Qualities),
                IncludedRecipes = included.BuildRecipeShortList(),
                IncludedPlantProcesses = included.BuildPlantShortList(),
                IncludedAssemblers = Sort(included.Assemblers),
                IncludedModules = Sort(included.Modules),
                IncludedBeacons = Sort(included.Beacons),
                Solver = WriteSolver(graph),
                DefaultBeltName = graph.DefaultBelt?.Name,
                DefaultInserterName = graph.DefaultInserter?.Name,
                DefaultPumpName = graph.DefaultPump?.Name,
                DefaultFluidTransport = graph.DefaultFluidTransport == TransportKind.Pipeline && graph.DefaultBelt is null && graph.DefaultInserter is null && graph.DefaultPump is null ? null : graph.DefaultFluidTransport,
                Research = graph.SerializeNodeIdSet is not null || graph.Research.Equals(ResearchState.None) ? null : WriteResearch(graph.Research),
                Networks = [.. includedNetworks.Select(WriteNetwork)],
                Nodes = [.. includedNodes.Select(WriteNode)],
                Links = [.. includedLinks.Select(WriteLink)]
            };
        }

        public static KeyNodeClipboardSaveData WriteKeyNodeClipboard(bool keyNode, string title) =>
            new(keyNode, title);

        private static ResearchSaveData WriteResearch(ResearchState research) => new() {
            SaveName = research.Source?.SaveName,
            SavePath = research.Source?.SavePath,
            TicksPlayed = research.Source?.TicksPlayed,
            SyncedAtUtc = research.Source?.SyncedAtUtc,
            Values = research.Values.ToDictionary(p => p.Key.ToString(), p => p.Value),
            SyncedValues = research.SyncedValues.ToDictionary(p => p.Key.ToString(), p => p.Value),
            RecipeProductivity = research.RecipeProductivity.ToDictionary(p => p.Key, p => p.Value),
            SyncedRecipeProductivity = research.SyncedRecipeProductivity.ToDictionary(p => p.Key, p => p.Value),
            Technologies = [.. research.Technologies]
        };

        private static ProductionGraphSolverSaveData WriteSolver(ProductionGraph graph) => new() {
            EnableExtraProductivityForNonMiners = graph.EnableExtraProductivityForNonMiners,
            DefaultNodeDirection = graph.DefaultNodeDirection,
            PullOutputNodes = graph.PullOutputNodes,
            PullOutputNodesPower = graph.PullOutputNodesPower,
            LowPriorityPower = graph.LowPriorityPower,
            MaxQualitySteps = graph.MaxQualitySteps,
            DefaultQualityName = graph.DefaultAssemblerQuality?.Name ?? "normal"
        };

        private static NetworkSaveData WriteNetwork(Network network) => new(
            network.Id,
            network.Kind,
            network.Name,
            network.RoundTripSeconds,
            network.FlightDistanceTiles,
            network.FixedTrains,
            network.FixedRobots,
            network.Locomotives,
            network.Wagons);

        private static GraphLinkSaveData WriteLink(NodeLink link) => new(
            link.SupplierNode.NodeID,
            link.ConsumerNode.NodeID,
            link.Item.Item?.Name ?? "ItemNameError",
            link.Item.Quality?.Name ?? "QualityError") {
            Routing = link.Routing,
            Waypoints = link.Waypoints,
            Transport = link.Transport,
            BeltName = link.Belt?.Name,
            PumpName = link.Pump?.Name,
            OwnBelt = link.OwnBelt,
            Stacked = link.Stacked,
            FixedLanes = link.FixedLanes,
            FixedPumps = link.FixedPumps
        };

        private static GraphNodeSaveData WriteNode(BaseNode node) {
            var baseFields = new NodeFields(
                node.NodeID,
                node.Location,
                node.RateType,
                node.RateType == RateType.Manual ? node.DesiredSetValue : null,
                node.NodeDirection,
                node.KeyNode ? node.KeyNodeTitle : null);

            return node switch {
                RocketSiloNode silo => new RocketSiloNodeSaveData(WriteRecipeNode(baseFields, silo)) {
                    Cargo = [.. silo.CargoItems.Where(item => silo.RateFor(item) != CargoRate.Auto).Select(item => new CargoSaveData(
                        item.Item?.Name ?? "ItemNameError",
                        item.Quality?.Name ?? "QualityError",
                        silo.RateFor(item).RateType,
                        silo.RateFor(item).DesiredPerSec))],
                    LaunchSeconds = silo.TypedLaunchSeconds
                },
                RecipeNode rnode => WriteRecipeNode(baseFields, rnode),
                NetworkNode nnode => new NetworkNodeSaveData {
                    NodeId = baseFields.NodeId,
                    Location = baseFields.Location,
                    RateType = baseFields.RateType,
                    DesiredSetValue = baseFields.DesiredSetValue,
                    Direction = baseFields.Direction,
                    KeyNodeTitle = baseFields.KeyNodeTitle,
                    NetworkId = nnode.Network?.Id ?? -1,
                    StationInserterName = nnode.StationInserter?.Name,
                    InsertersPerWagon = nnode.InsertersPerWagon,
                    StationPumpName = nnode.StationPump?.Name,
                    PumpsPerWagon = nnode.PumpsPerWagon
                },
                PlantNode pnode => new PlantNodeSaveData {
                    NodeId = baseFields.NodeId,
                    Location = baseFields.Location,
                    RateType = baseFields.RateType,
                    DesiredSetValue = baseFields.DesiredSetValue,
                    Direction = baseFields.Direction,
                    KeyNodeTitle = baseFields.KeyNodeTitle,
                    PlantProcessId = pnode.BasePlantProcess.PlantID,
                    QualityName = pnode.Seed.Quality?.Name ?? "QualityError",
                    AssemblerName = pnode.Tower?.Assembler.Name,
                    AssemblerQualityName = pnode.Tower?.Quality.Name,
                    AssemblerModules = pnode.Tower is null ? [] : WriteModules(pnode.TowerModules)
                },
                ConsumerNode cnode => new ConsumerNodeSaveData {
                    NodeId = baseFields.NodeId,
                    Location = baseFields.Location,
                    RateType = baseFields.RateType,
                    DesiredSetValue = baseFields.DesiredSetValue,
                    Direction = baseFields.Direction,
                    KeyNodeTitle = baseFields.KeyNodeTitle,
                    ItemName = cnode.ConsumedItem.Item?.Name ?? "ItemNameError",
                    QualityName = cnode.ConsumedItem.Quality?.Name ?? "QualityError"
                },
                SupplierNode snode => new SupplierNodeSaveData {
                    NodeId = baseFields.NodeId,
                    Location = baseFields.Location,
                    RateType = baseFields.RateType,
                    DesiredSetValue = baseFields.DesiredSetValue,
                    Direction = baseFields.Direction,
                    KeyNodeTitle = baseFields.KeyNodeTitle,
                    ItemName = snode.SuppliedItem.Item?.Name ?? "ItemNameError",
                    QualityName = snode.SuppliedItem.Quality?.Name ?? "QualityError",
                    DesiredRatePerSec = snode.RateType == RateType.Manual ? snode.DesiredRatePerSec : null
                },
                PassthroughNode passnode => new PassthroughNodeSaveData {
                    NodeId = baseFields.NodeId,
                    Location = baseFields.Location,
                    RateType = baseFields.RateType,
                    DesiredSetValue = baseFields.DesiredSetValue,
                    Direction = baseFields.Direction,
                    KeyNodeTitle = baseFields.KeyNodeTitle,
                    ItemName = passnode.PassthroughItem.Item?.Name ?? "ItemNameError",
                    QualityName = passnode.PassthroughItem.Quality?.Name ?? "QualityError",
                    DesiredRatePerSec = passnode.RateType == RateType.Manual ? passnode.DesiredRatePerSec : null,
                    SimpleDraw = passnode.SimpleDraw
                },
                SpoilNode spoilnode => new SpoilNodeSaveData {
                    NodeId = baseFields.NodeId,
                    Location = baseFields.Location,
                    RateType = baseFields.RateType,
                    DesiredSetValue = baseFields.DesiredSetValue,
                    Direction = baseFields.Direction,
                    KeyNodeTitle = baseFields.KeyNodeTitle,
                    InputItemName = spoilnode.InputItem.Item?.Name ?? "ItemNameError",
                    OutputItemName = spoilnode.OutputItem.Item?.Name ?? "ItemNameError",
                    QualityName = spoilnode.InputItem.Quality?.Name ?? "QualityError"
                },
                _ => throw new NotSupportedException($"Unsupported node type: {node.GetType().Name}")
            };
        }

        private static RecipeNodeSaveData WriteRecipeNode(NodeFields baseFields, RecipeNode rnode) {
            BeaconQualityPair beaconPair = rnode.SelectedBeacon;
            bool hasBeacon = beaconPair.Beacon is not null && beaconPair.Quality is not null;

            return new RecipeNodeSaveData {
                NodeId = baseFields.NodeId,
                Location = baseFields.Location,
                RateType = baseFields.RateType,
                DesiredSetValue = baseFields.DesiredSetValue,
                Direction = baseFields.Direction,
                KeyNodeTitle = baseFields.KeyNodeTitle,
                RecipeId = rnode.BaseRecipe.Recipe?.RecipeID ?? 0,
                RecipeQualityName = rnode.BaseRecipe.Quality?.Name ?? "normal",
                NeighbourCount = rnode.NeighbourCount,
                ExtraProductivityBonus = rnode.ExtraProductivityBonus,
                LowPriority = rnode.LowPriority,
                Inputs = rnode.InputLogisticsByItemName.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(p => p.Key, p => new InputLogisticsSaveData(p.Value.Inserter?.Name, p.Value.FixedInserters)),
                AssemblerName = rnode.SelectedAssembler.Assembler.Name,
                AssemblerQualityName = rnode.SelectedAssembler.Quality.Name,
                AssemblerModules = WriteModules(rnode.AssemblerModules),
                FuelName = rnode.Fuel?.Name,
                BurntResultName = rnode.FuelRemains?.Name,
                BeaconName = beaconPair.Beacon is IBeacon beacon ? beacon.Name : null,
                BeaconQualityName = beaconPair.Quality is IQuality beaconQuality ? beaconQuality.Name : null,
                BeaconModules = hasBeacon ? WriteModules(rnode.BeaconModules) : [],
                BeaconCount = hasBeacon ? rnode.BeaconCount : 0,
                BeaconsPerAssembler = hasBeacon ? rnode.BeaconsPerAssembler : 0,
                BeaconsConst = hasBeacon ? rnode.BeaconsConst : 0
            };
        }

        private static List<ModuleQualitySaveData> WriteModules(IEnumerable<ModuleQualityPair> modules) =>
            [.. modules.Select(m => new ModuleQualitySaveData(m.Module.Name, m.Quality.Name))];

        private static List<string> Sort(IEnumerable<string> names) =>
            [.. names.OrderBy(n => n, StringComparer.Ordinal)];

        private static List<KeyValuePair<string, int>> SortQualities(IEnumerable<KeyValuePair<string, int>> qualities) =>
            [.. qualities.OrderBy(q => q.Key, StringComparer.Ordinal)];

        private readonly record struct NodeFields(
            int NodeId,
            System.Drawing.Point Location,
            RateType RateType,
            double? DesiredSetValue,
            NodeDirection Direction,
            string? KeyNodeTitle);
    }
}
