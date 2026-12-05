using Foreman.DataCaching;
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
    /// <summary>Applies parsed save documents to <see cref="ProductionGraph"/> and related UI state.</summary>
    public static class GraphSaveLoader {
        private sealed class GraphImportContext(
            Dictionary<string, IQuality?> qualityLinks,
            Dictionary<long, IRecipe> recipeLinks,
            Dictionary<long, IPlantProcess> plantProcessLinks,
            Dictionary<int, Network> networkLinks) {
            public Dictionary<string, IQuality?> QualityLinks { get; } = qualityLinks;
            public Dictionary<long, IRecipe> RecipeLinks { get; } = recipeLinks;
            public Dictionary<long, IPlantProcess> PlantProcessLinks { get; } = plantProcessLinks;
            public Dictionary<int, Network> NetworkLinks { get; } = networkLinks;
        }

        public static ProductionGraph.NewNodeBatch LoadProductionGraph(
            ProductionGraph graph,
            DataCache cache,
            ProductionGraphSaveDocument document,
            bool applySolverSettings,
            bool applyResearch,
            LinkRouting defaultLinkRouting = LinkRouting.Rounded) {
            var newNodeCollection = new ProductionGraph.NewNodeBatch();
            var oldNodeIndices = new Dictionary<int, BaseNode>();

            try {
                GraphImportContext import = ImportIncludedEntities(cache, document);

                if (applySolverSettings && document.Solver is not null)
                    ApplySolverSettings(graph, document.Solver, import);

                if (applySolverSettings)
                    ApplyLogisticsDefaults(graph, cache, document);

                foreach (NetworkSaveData network in document.Networks)
                    import.NetworkLinks[network.Id] = graph.ResolveLoadedNetwork(network);

                foreach (GraphNodeSaveData nodeData in document.Nodes) {
                    BaseNode? newNode = CreateNode(graph, cache, import, nodeData, newNodeCollection);
                    if (newNode is not null)
                        oldNodeIndices[nodeData.NodeId] = newNode;
                }

                foreach (GraphLinkSaveData link in document.Links.OrderBy(l => oldNodeIndices.TryGetValue(l.ConsumerId, out BaseNode? target) && target is NetworkNode ? 0 : 1)) {
                    if (!oldNodeIndices.TryGetValue(link.SupplierId, out BaseNode? supplier)
                        || !oldNodeIndices.TryGetValue(link.ConsumerId, out BaseNode? consumer))
                        continue;

                    if (!import.QualityLinks.TryGetValue(link.QualityName, out IQuality? quality) || quality is null)
                        continue;

                    ItemQualityPair item = cache.Items.ContainsKey(link.ItemName)
                        ? new ItemQualityPair(cache.Items[link.ItemName], quality)
                        : new ItemQualityPair(cache.MissingItems[link.ItemName], quality);

                    if (LinkChecker.IsPossibleConnection(item, supplier, consumer) || LinkChecker.IsRestorablePull(item, supplier, consumer)) {
                        NodeLink created = graph.CreateLink(supplier, consumer, item, link.Routing ?? defaultLinkRouting, restoring: true);
                        created.Waypoints = [.. link.Waypoints];
                        ApplyLinkLogistics(created, cache, link);
                        newNodeCollection.NewLinks.Add(created);
                    }
                }

                ApplyCargoRates(document, cache, import, oldNodeIndices);

                if (applyResearch)
                    graph.Research = ReadResearch(document.Research, cache);
            } catch (Exception e) {
                ErrorLogging.LogException(e, "Error loading nodes into production graph");
                graph.DeleteNodes(newNodeCollection.NewNodes);
                return new ProductionGraph.NewNodeBatch();
            }

            return newNodeCollection;
        }

        private static GraphImportContext ImportIncludedEntities(DataCache cache, ProductionGraphSaveDocument document) {
            cache.ProcessImportedItemsSet(document.IncludedItems);
            Dictionary<string, IQuality?> qualityLinks = cache.ProcessImportedQualitiesSet(document.IncludedQualities);
            cache.ProcessImportedAssemblersSet(document.IncludedAssemblers);
            cache.ProcessImportedModulesSet(document.IncludedModules);
            cache.ProcessImportedBeaconsSet(document.IncludedBeacons);
            Dictionary<long, IRecipe> recipeLinks = cache.ProcessImportedRecipesSet(document.IncludedRecipes);
            Dictionary<long, IPlantProcess> plantProcessLinks = cache.ProcessImportedPlantProcessesSet(document.IncludedPlantProcesses);
            return new GraphImportContext(qualityLinks, recipeLinks, plantProcessLinks, []);
        }

        private static void ApplySolverSettings(
            ProductionGraph graph,
            ProductionGraphSolverSaveData solver,
            GraphImportContext import) {
            graph.EnableExtraProductivityForNonMiners = solver.EnableExtraProductivityForNonMiners;
            graph.DefaultNodeDirection = solver.DefaultNodeDirection;
            graph.PullOutputNodes = solver.PullOutputNodes;
            graph.PullOutputNodesPower = solver.PullOutputNodesPower;
            graph.LowPriorityPower = solver.LowPriorityPower;
            graph.MaxQualitySteps = solver.MaxQualitySteps;
            if (import.QualityLinks.TryGetValue(solver.DefaultQualityName, out IQuality? defaultQuality))
                graph.DefaultAssemblerQuality = defaultQuality;
        }

        private static void ApplyLogisticsDefaults(ProductionGraph graph, DataCache cache, ProductionGraphSaveDocument document) {
            IBelt? belt = null;
            IInserter? inserter = null;
            IPump? pump = null;
            if (document.DefaultBeltName is not null)
                cache.Belts.TryGetValue(document.DefaultBeltName, out belt);
            if (document.DefaultInserterName is not null)
                cache.Inserters.TryGetValue(document.DefaultInserterName, out inserter);
            if (document.DefaultPumpName is not null)
                cache.Pumps.TryGetValue(document.DefaultPumpName, out pump);
            graph.ApplyLoadedLogisticsDefaults(belt, inserter, pump, document.DefaultFluidTransport);
        }

        private static void ApplyLinkLogistics(NodeLink link, DataCache cache, GraphLinkSaveData data) {
            if (data.Transport is TransportKind transport && TransportKinds.AllowedFor(link.Item).Contains(transport))
                link.Transport = transport;
            if (data.BeltName is not null && cache.Belts.TryGetValue(data.BeltName, out IBelt? belt))
                link.Belt = belt;
            if (data.PumpName is not null && cache.Pumps.TryGetValue(data.PumpName, out IPump? pump))
                link.Pump = pump;
            link.OwnBelt = data.OwnBelt;
            link.Stacked = data.Stacked;
            link.FixedLanes = data.FixedLanes is int lanes ? Math.Clamp(lanes, 1, 999) : null;
            link.FixedPumps = data.FixedPumps is int pumps ? Math.Clamp(pumps, 1, 99) : null;
        }

        private static void ApplyCargoRates(ProductionGraphSaveDocument document, DataCache cache, GraphImportContext import, Dictionary<int, BaseNode> nodes) {
            foreach (RocketSiloNodeSaveData data in document.Nodes.OfType<RocketSiloNodeSaveData>()) {
                if (!nodes.TryGetValue(data.NodeId, out BaseNode? node) || node is not RocketSiloNode silo)
                    continue;
                foreach (CargoSaveData cargo in data.Cargo) {
                    if (!import.QualityLinks.TryGetValue(cargo.QualityName, out IQuality? quality) || quality is null)
                        continue;
                    ItemQualityPair item = silo.CargoItems.FirstOrDefault(i => i.Item?.Name == cargo.ItemName && i.Quality == quality);
                    if (item)
                        silo.StoreCargoRate(item, new CargoRate(cargo.RateType, cargo.DesiredPerSec));
                }
            }
        }

        private static void ApplyInputLogistics(RecipeNode node, DataCache cache, RecipeNodeSaveData data) {
            foreach ((string itemName, InputLogisticsSaveData input) in data.Inputs) {
                IInserter? inserter = input.InserterName is not null && cache.Inserters.TryGetValue(input.InserterName, out IInserter? found) ? found : null;
                int? fixedInserters = input.FixedInserters is int count ? Math.Clamp(count, 1, 99) : null;
                node.StoreInputLogistics(itemName, new InputLogistics(inserter, fixedInserters));
            }
        }

        private static ResearchState ReadResearch(ResearchSaveData? data, DataCache cache) {
            if (data is null)
                return ResearchState.None;

            ResearchSource? source = data.SaveName is not null && data.SavePath is not null && data.SyncedAtUtc is DateTime syncedAt
                ? new ResearchSource(data.SaveName, data.SavePath, data.TicksPlayed, syncedAt)
                : null;
            return ResearchStateMapper.MoveRocketPart(new ResearchState(
                source,
                ReadFields(data.Values),
                ReadFields(data.SyncedValues),
                data.RecipeProductivity,
                data.SyncedRecipeProductivity,
                data.Technologies), cache);
        }

        private static Dictionary<ResearchField, double> ReadFields(IReadOnlyDictionary<string, double> values) {
            Dictionary<ResearchField, double> fields = [];
            foreach ((string name, double value) in values)
                if (Enum.TryParse(name, out ResearchField field) && field.ToString() == name)
                    fields[field] = value;
            return fields;
        }

        private static BaseNode? CreateNode(
            ProductionGraph graph,
            DataCache cache,
            GraphImportContext import,
            GraphNodeSaveData nodeData,
            ProductionGraph.NewNodeBatch newNodeCollection) {
            BaseNode? newNode = nodeData switch {
                ConsumerNodeSaveData consumer => CreateConsumerNode(graph, cache, import, consumer, newNodeCollection),
                SupplierNodeSaveData supplier => CreateSupplierNode(graph, cache, import, supplier, newNodeCollection),
                PassthroughNodeSaveData passthrough => CreatePassthroughNode(graph, cache, import, passthrough, newNodeCollection),
                SpoilNodeSaveData spoil => CreateSpoilNode(graph, cache, import, spoil, newNodeCollection),
                PlantNodeSaveData plant => CreatePlantNode(graph, cache, import, plant, newNodeCollection),
                NetworkNodeSaveData network => CreateNetworkNode(graph, cache, import, network, newNodeCollection),
                RecipeNodeSaveData recipe => CreateRecipeNode(graph, cache, import, recipe, newNodeCollection),
                _ => null
            };

            if (newNode is null)
                return null;

            newNode.RateType = nodeData.RateType;
            if (newNode.RateType == RateType.Manual) {
                double manualValue = nodeData.DesiredSetValue
                    ?? (nodeData as SupplierNodeSaveData)?.DesiredRatePerSec
                    ?? (nodeData as PassthroughNodeSaveData)?.DesiredRatePerSec
                    ?? 0;
                newNode.DesiredSetValue = manualValue;
            }

            newNode.NodeDirection = nodeData.Direction;
            if (nodeData.KeyNodeTitle is not null) {
                newNode.KeyNode = true;
                newNode.KeyNodeTitle = nodeData.KeyNodeTitle;
            }

            return newNode;
        }

        private static BaseNode? CreateConsumerNode(
            ProductionGraph graph,
            DataCache cache,
            GraphImportContext import,
            ConsumerNodeSaveData data,
            ProductionGraph.NewNodeBatch newNodeCollection) {
            if (!import.QualityLinks.TryGetValue(data.QualityName, out IQuality? quality) || quality is null)
                return null;

            IItem item = ResolveItem(cache, data.ItemName);
            return TrackCreatedNode(newNodeCollection, graph.CreateConsumerNode(new ItemQualityPair(item, quality), data.Location));
        }

        private static BaseNode? CreateSupplierNode(
            ProductionGraph graph,
            DataCache cache,
            GraphImportContext import,
            SupplierNodeSaveData data,
            ProductionGraph.NewNodeBatch newNodeCollection) {
            if (!import.QualityLinks.TryGetValue(data.QualityName, out IQuality? quality) || quality is null)
                return null;

            IItem item = ResolveItem(cache, data.ItemName);
            return TrackCreatedNode(newNodeCollection, graph.CreateSupplierNode(new ItemQualityPair(item, quality), data.Location));
        }

        private static BaseNode? CreatePassthroughNode(
            ProductionGraph graph,
            DataCache cache,
            GraphImportContext import,
            PassthroughNodeSaveData data,
            ProductionGraph.NewNodeBatch newNodeCollection) {
            if (!import.QualityLinks.TryGetValue(data.QualityName, out IQuality? quality) || quality is null)
                return null;

            IItem item = ResolveItem(cache, data.ItemName);
            BaseNode newNode = graph.CreatePassthroughNode(new ItemQualityPair(item, quality), data.Location);
            if (newNode is PassthroughNode passthrough)
                passthrough.SimpleDraw = data.SimpleDraw;
            return TrackCreatedNode(newNodeCollection, newNode);
        }

        private static BaseNode? CreateSpoilNode(
            ProductionGraph graph,
            DataCache cache,
            GraphImportContext import,
            SpoilNodeSaveData data,
            ProductionGraph.NewNodeBatch newNodeCollection) {
            if (!import.QualityLinks.TryGetValue(data.QualityName, out IQuality? quality) || quality is null)
                return null;

            IItem inputItem = ResolveItem(cache, data.InputItemName);
            IItem outputItem = ResolveItem(cache, data.OutputItemName);
            return TrackCreatedNode(newNodeCollection, graph.CreateSpoilNode(new ItemQualityPair(inputItem, quality), outputItem, data.Location));
        }

        private static BaseNode? CreatePlantNode(
            ProductionGraph graph,
            DataCache cache,
            GraphImportContext import,
            PlantNodeSaveData data,
            ProductionGraph.NewNodeBatch newNodeCollection) {
            if (!import.QualityLinks.TryGetValue(data.QualityName, out IQuality? quality) || quality is null)
                return null;
            if (!import.PlantProcessLinks.TryGetValue(data.PlantProcessId, out IPlantProcess? plantProcess))
                return null;

            PlantNode node = graph.CreatePlantNode(plantProcess, quality, data.Location);
            if (data.AssemblerName is not null && data.AssemblerQualityName is not null
                && import.QualityLinks.TryGetValue(data.AssemblerQualityName, out IQuality? towerQuality) && towerQuality is not null) {
                if (cache.Assemblers.TryGetValue(data.AssemblerName, out IAssembler? tower))
                    node.Tower = new AssemblerQualityPair(tower, towerQuality);
                else if (cache.MissingAssemblers.TryGetValue(data.AssemblerName, out IAssembler? missingTower))
                    node.Tower = new AssemblerQualityPair(missingTower, towerQuality);
            }
            if (node.Tower is not null)
                foreach (ModuleQualitySaveData module in data.AssemblerModules)
                    AddModule(cache, import, node.TowerModulesAdd, module);
            node.UpdateState();
            return TrackCreatedNode(newNodeCollection, node);
        }

        private static BaseNode? CreateNetworkNode(
            ProductionGraph graph,
            DataCache cache,
            GraphImportContext import,
            NetworkNodeSaveData data,
            ProductionGraph.NewNodeBatch newNodeCollection) {
            NetworkNode node = import.NetworkLinks.TryGetValue(data.NetworkId, out Network? network)
                ? graph.CreateNetworkNode(network, data.Location)
                : graph.CreateDetachedNetworkNode(data.Location);
            node.StationInserter = data.StationInserterName is not null && cache.Inserters.TryGetValue(data.StationInserterName, out IInserter? inserter) ? inserter : null;
            node.InsertersPerWagon = Math.Clamp(data.InsertersPerWagon, 1, 12);
            node.StationPump = data.StationPumpName is not null && cache.Pumps.TryGetValue(data.StationPumpName, out IPump? pump) ? pump : null;
            node.PumpsPerWagon = Math.Clamp(data.PumpsPerWagon, 1, 3);
            return TrackCreatedNode(newNodeCollection, node);
        }

        private static BaseNode? CreateRecipeNode(
            ProductionGraph graph,
            DataCache cache,
            GraphImportContext import,
            RecipeNodeSaveData data,
            ProductionGraph.NewNodeBatch newNodeCollection) {
            if (!import.QualityLinks.TryGetValue(data.RecipeQualityName, out IQuality? recipeQuality) || recipeQuality is null)
                return null;
            if (!import.RecipeLinks.TryGetValue(data.RecipeId, out IRecipe? recipe))
                return null;

            IRocketSilo? silo = data is RocketSiloNodeSaveData ? cache.SiloFor(recipe) : null;
            BaseNode? newNode = null;
            graph.CreateRecipeNodeWithSetup(new RecipeQualityPair(recipe, recipeQuality), data.Location, rNode => {
                var rNodeController = (RecipeNodeController)rNode.Controller;
                rNode.LowPriority = data.LowPriority;
                ApplyInputLogistics(rNode, cache, data);
                rNode.NeighbourCount = data.NeighbourCount;
                rNode.ExtraProductivityBonus = data.ExtraProductivityBonus;

                if (import.QualityLinks.TryGetValue(data.AssemblerQualityName, out IQuality? assemblerQuality) && assemblerQuality is not null) {
                    if (cache.Assemblers.TryGetValue(data.AssemblerName, out IAssembler? assembler))
                        rNodeController.SetAssembler(new AssemblerQualityPair(assembler, assemblerQuality));
                    else if (cache.MissingAssemblers.TryGetValue(data.AssemblerName, out IAssembler? missingAssembler))
                        rNodeController.SetAssembler(new AssemblerQualityPair(missingAssembler, assemblerQuality));
                }

                foreach (ModuleQualitySaveData module in data.AssemblerModules)
                    AddModule(cache, import, rNodeController.AddAssemblerModule, module);

                if (data.FuelName is not null) {
                    if (cache.Items.TryGetValue(data.FuelName, out IItem? fuel))
                        rNodeController.SetFuel(fuel);
                    else if (cache.MissingItems.TryGetValue(data.FuelName, out IItem? missingFuel))
                        rNodeController.SetFuel(missingFuel);
                } else if (rNode.SelectedAssembler.Assembler.IsBurner)
                    rNodeController.SetFuel(null);

                if (data.BurntResultName is not null) {
                    IItem? burntItem = cache.Items.TryGetValue(data.BurntResultName, out IItem? known) ? known : null;
                    if (burntItem is null)
                        cache.MissingItems.TryGetValue(data.BurntResultName, out burntItem);
                    if (rNode.FuelRemains != burntItem)
                        rNode.SetBurntOverride(burntItem);
                } else if (rNode.Fuel?.BurnResult is not null)
                    rNode.SetBurntOverride(null);

                if (data.BeaconName is not null
                    && import.QualityLinks.TryGetValue(data.BeaconQualityName ?? "", out IQuality? beaconQuality)
                    && beaconQuality is not null) {
                    if (cache.Beacons.ContainsKey(data.BeaconName))
                        rNodeController.SetBeacon(new BeaconQualityPair(cache.Beacons[data.BeaconName], beaconQuality));
                    else
                        rNodeController.SetBeacon(new BeaconQualityPair(cache.MissingBeacons[data.BeaconName], beaconQuality));

                    foreach (ModuleQualitySaveData module in data.BeaconModules)
                        AddModule(cache, import, rNodeController.AddBeaconModule, module);

                    rNode.BeaconCount = data.BeaconCount;
                    rNode.BeaconsPerAssembler = data.BeaconsPerAssembler;
                    rNode.BeaconsConst = data.BeaconsConst;
                }

                newNodeCollection.NewNodes.Add(rNode);
                if (rNode is RocketSiloNode siloNode && data is RocketSiloNodeSaveData siloData)
                    siloNode.TypedLaunchSeconds = siloData.LaunchSeconds is double seconds ? Math.Clamp(seconds, 1, 600) : null;

                newNode = rNode;
            }, silo);

            return newNode;
        }

        private static BaseNode? TrackCreatedNode(ProductionGraph.NewNodeBatch newNodeCollection, BaseNode node) {
            newNodeCollection.NewNodes.Add(node);
            return node;
        }

        private static IItem ResolveItem(DataCache cache, string itemName) =>
            cache.Items.TryGetValue(itemName, out IItem? known) && known is not null
                ? known
                : cache.MissingItems[itemName];

        private static void AddModule(
            DataCache cache,
            GraphImportContext import,
            Action<ModuleQualityPair> add,
            ModuleQualitySaveData moduleData) {
            if (!import.QualityLinks.TryGetValue(moduleData.QualityName, out IQuality? moduleQuality) || moduleQuality is null)
                return;
            if (cache.Modules.TryGetValue(moduleData.ModuleName, out IModule? module))
                add(new ModuleQualityPair(module, moduleQuality));
            else if (cache.MissingModules.TryGetValue(moduleData.ModuleName, out module))
                add(new ModuleQualityPair(module, moduleQuality));
        }

    }
}
