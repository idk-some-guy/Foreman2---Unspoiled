using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Foreman.Graph {
    internal sealed class ProductionGraphEditor(ProductionGraph graph, GraphEntityRegistry registry) : IProductionGraphEditor {
        private readonly ProductionGraph _graph = graph;
        private readonly GraphEntityRegistry _registry = registry;

        public ProductionGraph Graph => _graph;

        public NodeId CreateSupplierNode(ItemQualityPair item, Point location) =>
            RegisterCreatedNode(_graph.CreateSupplierNode(item, location));

        public NodeId CreateConsumerNode(ItemQualityPair item, Point location) =>
            RegisterCreatedNode(_graph.CreateConsumerNode(item, location));

        public NodeId CreatePassthroughNode(ItemQualityPair item, Point location) =>
            RegisterCreatedNode(_graph.CreatePassthroughNode(item, location));

        public NodeId CreateRecipeNode(RecipeQualityPair recipe, Point location) =>
            RegisterCreatedNode(_graph.CreateRecipeNode(recipe, location));

        public NodeId CreateRocketSiloNode(RecipeQualityPair recipe, Point location) =>
            RegisterCreatedNode(recipe.Recipe is { } definition && definition.Owner.SiloFor(definition) is { } silo
                ? _graph.CreateRocketSiloNode(recipe, silo, location)
                : _graph.CreateRecipeNode(recipe, location));

        public NodeId CreateSpoilNode(ItemQualityPair inputItem, IItem outputItem, Point location) =>
            RegisterCreatedNode(_graph.CreateSpoilNode(inputItem, outputItem, location));

        public NodeId CreatePlantNode(IPlantProcess plantProcess, IQuality quality, Point location) =>
            RegisterCreatedNode(_graph.CreatePlantNode(plantProcess, quality, location));

        public Network CreateNetwork(NetworkKind kind) => _graph.CreateNetwork(kind);

        public bool RenameNetwork(int networkId, string name) =>
            FindNetwork(networkId) is { } network && _graph.RenameNetwork(network, name);

        public void DeleteNetwork(int networkId) {
            if (FindNetwork(networkId) is { } network)
                _graph.DeleteNetwork(network);
        }

        public void SetNetworkFigure(int networkId, double? value) {
            if (FindNetwork(networkId) is { } network)
                _graph.SetNetworkFigure(network, value);
        }

        public void SetNetworkLayout(int networkId, int locomotives, int wagons) {
            if (FindNetwork(networkId) is { } network)
                _graph.SetNetworkLayout(network, locomotives, wagons);
        }

        public void SetNetworkFixed(int networkId, int? count) {
            if (FindNetwork(networkId) is { } network)
                _graph.SetNetworkFixed(network, count);
        }

        public NodeId CreateNetworkNode(int networkId, Point location) =>
            RegisterCreatedNode(_graph.CreateNetworkNode(FindNetwork(networkId) ?? throw new InvalidOperationException("Network does not exist."), location));

        public void MoveToNetwork(NodeId id, int networkId) {
            if (_registry.TryGetNode(id, out BaseNode? node) && node is NetworkNode networkNode && FindNetwork(networkId) is { } network)
                _graph.MoveToNetwork(networkNode, network);
        }

        public void SetStationInserter(NodeId id, string? inserterName) {
            if (_registry.TryGetNode(id, out BaseNode? node) && node is NetworkNode networkNode)
                ((NetworkNodeController)networkNode.Controller).SetStationInserter(inserterName is not null && _graph.LogisticsCache?.Inserters.TryGetValue(inserterName, out IInserter? inserter) == true ? inserter : null);
        }

        public void SetInsertersPerWagon(NodeId id, int count) {
            if (_registry.TryGetNode(id, out BaseNode? node) && node is NetworkNode networkNode)
                ((NetworkNodeController)networkNode.Controller).SetInsertersPerWagon(count);
        }

        public void SetStationPump(NodeId id, string? pumpName) {
            if (_registry.TryGetNode(id, out BaseNode? node) && node is NetworkNode networkNode)
                ((NetworkNodeController)networkNode.Controller).SetStationPump(pumpName is not null && _graph.LogisticsCache?.Pumps.TryGetValue(pumpName, out IPump? pump) == true ? pump : null);
        }

        public void SetPumpsPerWagon(NodeId id, int count) {
            if (_registry.TryGetNode(id, out BaseNode? node) && node is NetworkNode networkNode)
                ((NetworkNodeController)networkNode.Controller).SetPumpsPerWagon(count);
        }

        private Network? FindNetwork(int networkId) => _graph.Networks.FirstOrDefault(n => n.Id == networkId);

        public LinkRouting DefaultLinkRouting { get; set; } = LinkRouting.Rounded;

        public LinkId CreateLink(NodeId supplierId, NodeId consumerId, ItemQualityPair item, LinkRouting? routing = null) {
            if (!_registry.TryGetNode(supplierId, out BaseNode? supplier) || supplier is null)
                throw new InvalidOperationException("Supplier node is not registered.");
            if (!_registry.TryGetNode(consumerId, out BaseNode? consumer) || consumer is null)
                throw new InvalidOperationException("Consumer node is not registered.");

            NodeLink link = _graph.CreateLink(supplier, consumer, item, routing ?? DefaultLinkRouting);
            if (!_registry.TryGetLinkId(link, out LinkId id))
                id = _registry.RegisterLink(link);
            return id;
        }

        public void DeleteNode(NodeId id) {
            if (_registry.TryGetNode(id, out BaseNode? node) && node is not null)
                _graph.DeleteNode(node);
        }

        public void DeleteLink(LinkId id) {
            if (_registry.TryGetLink(id, out NodeLink? link) && link is not null)
                _graph.DeleteLink(link);
        }

        public void SetLinkRouting(LinkId id, LinkRouting routing) {
            if (_registry.TryGetLink(id, out NodeLink? link) && link is not null)
                link.Controller.SetRouting(routing);
        }

        public void SetLinkWaypoints(LinkId id, IReadOnlyList<Point> waypoints) {
            if (_registry.TryGetLink(id, out NodeLink? link) && link is not null)
                link.Controller.SetWaypoints(waypoints);
        }

        public void SetLinkTransport(LinkId id, TransportKind? transport) {
            if (_registry.TryGetLink(id, out NodeLink? link) && link is not null)
                link.Controller.SetTransport(transport);
        }

        public void SetLinkBelt(LinkId id, string? beltName) {
            if (_registry.TryGetLink(id, out NodeLink? link) && link is not null)
                link.Controller.SetBelt(beltName is not null && link.Item.Item?.Owner.Belts.TryGetValue(beltName, out IBelt? belt) == true ? belt : null);
        }

        public void SetLinkPump(LinkId id, string? pumpName) {
            if (_registry.TryGetLink(id, out NodeLink? link) && link is not null)
                link.Controller.SetPump(pumpName is not null && link.Item.Item?.Owner.Pumps.TryGetValue(pumpName, out IPump? pump) == true ? pump : null);
        }

        public void SetLinkOwnBelt(LinkId id, bool ownBelt) {
            if (_registry.TryGetLink(id, out NodeLink? link) && link is not null)
                link.Controller.SetOwnBelt(ownBelt);
        }

        public void SetLinkStacked(LinkId id, bool stacked) {
            if (_registry.TryGetLink(id, out NodeLink? link) && link is not null)
                link.Controller.SetStacked(stacked);
        }

        public void SetLinkFixedCount(LinkId id, int? count) {
            if (!_registry.TryGetLink(id, out NodeLink? link) || link is null)
                return;
            switch (link.EffectiveTransport) {
                case TransportKind.Belt:
                    link.Controller.SetFixedLanes(count);
                    break;
                case TransportKind.Pumped:
                    link.Controller.SetFixedPumps(count);
                    break;
            }
        }

        public void SetInputInserter(NodeId id, ItemQualityPair item, string? inserterName) {
            if (_registry.TryGetNode(id, out BaseNode? node) && node is RecipeNode recipe)
                ((RecipeNodeController)recipe.Controller).SetInputInserter(item, inserterName is not null && recipe.RecipeDefinition.Owner.Inserters.TryGetValue(inserterName, out IInserter? inserter) ? inserter : null);
        }

        public void SetInputFixedInserters(NodeId id, ItemQualityPair item, int? count) {
            if (_registry.TryGetNode(id, out BaseNode? node) && node is RecipeNode recipe)
                ((RecipeNodeController)recipe.Controller).SetInputFixedInserters(item, count);
        }

        public void SetCargoRate(NodeId id, ItemQualityPair item, RateType rateType, double perSec) {
            if (_registry.TryGetNode(id, out BaseNode? node) && node is RocketSiloNode silo)
                ((RocketSiloNodeController)silo.Controller).SetCargoRate(item, new CargoRate(rateType, perSec));
        }

        public void SetLaunchSeconds(NodeId id, double? seconds) {
            if (_registry.TryGetNode(id, out BaseNode? node) && node is RocketSiloNode silo)
                ((RocketSiloNodeController)silo.Controller).SetLaunchSeconds(seconds);
        }

        public void SetLogisticsDefaults(string? belt, string? inserter, string? pump, TransportKind fluid) {
            DataCache? cache = _graph.LogisticsCache ?? _graph.Nodes.OfType<RecipeNode>().Select(n => n.RecipeDefinition.Owner).FirstOrDefault();
            if (cache is null)
                return;
            _graph.SetLogisticsDefaults(
                belt is not null && cache is not null && cache.Belts.TryGetValue(belt, out IBelt? b) ? b : null,
                inserter is not null && cache is not null && cache.Inserters.TryGetValue(inserter, out IInserter? i) ? i : null,
                pump is not null && cache is not null && cache.Pumps.TryGetValue(pump, out IPump? p) ? p : null,
                fluid);
        }

        public void SetLocation(NodeId id, Point location) =>
            RequestNodeController(id)?.SetLocation(location);

        public void SetDirection(NodeId id, NodeDirection direction) =>
            RequestNodeController(id)?.SetDirection(direction);

        public BaseNodeController? RequestNodeController(NodeId id) {
            return !_registry.TryGetNode(id, out BaseNode? node) || node is null ? null : _graph.RequestNodeController(node);
        }

        private NodeId RegisterCreatedNode(BaseNode node) {
            return _registry.TryGetNodeId(node, out NodeId id) ? id : _registry.RegisterNode(node);
        }
    }
}
