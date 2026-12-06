using Foreman.DataCaching.DataTypes;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using System;
using System.Linq;

namespace Foreman.Models.Nodes {
    public class NodeLink {
        private readonly NodeLinkController controller;
        public NodeLinkController Controller { get { return controller; } }

        public ItemQualityPair Item { get; private set; }
        public double ThroughputPerSec { get; internal set; }
        public double Throughput { get { return ThroughputPerSec * MyGraph.GetRateMultipler(); } }
        public bool IsValid { get; private set; }
        public LinkRouting Routing { get; internal set; }
        public System.Collections.Generic.IReadOnlyList<System.Drawing.Point> Waypoints { get; internal set; } = [];

        public TransportKind? Transport { get; internal set; }
        public IBelt? Belt { get; internal set; }
        public IPump? Pump { get; internal set; }
        public bool OwnBelt { get; internal set; }
        public bool Stacked { get; internal set; }
        public int? FixedLanes { get; internal set; }
        public int? FixedPumps { get; internal set; }
        public double OverrunPerSec { get; internal set; }

        public NetworkNode? NetworkEnd => ConsumerNode as NetworkNode ?? SupplierNode as NetworkNode;
        public TransportKind EffectiveTransport => NetworkEnd?.Network is { } network
            ? (network.Kind == NetworkKind.Train ? TransportKind.Train : TransportKind.Bots)
            : Transport ?? (Item.Item is IFluid ? MyGraph.DefaultFluidTransport : TransportKind.Belt);
        public IBelt? EffectiveBelt => Belt ?? MyGraph.DefaultBelt;
        public IPump? EffectivePump => Pump ?? MyGraph.DefaultPump;
        internal bool HasFixed => EffectiveTransport switch {
            TransportKind.Belt => FixedLanes is not null,
            TransportKind.Pumped => FixedPumps is not null,
            _ => false
        };

        public ProductionGraph MyGraph { get; }
        public BaseNode SupplierNode { get; }
        public BaseNode ConsumerNode { get; }
        internal NodeLink(ProductionGraph myGraph, BaseNode supplier, BaseNode consumer, ItemQualityPair item, LinkRouting routing) {
            MyGraph = myGraph;
            Routing = routing;
            SupplierNode = supplier;
            ConsumerNode = consumer;
            Item = item;

            controller = new NodeLinkController(this);

            IsValid = LinkChecker.IsPossibleConnection(Item, SupplierNode, ConsumerNode) || LinkChecker.IsRestorablePull(Item, SupplierNode, ConsumerNode); //only need to check once -> item & recipe temperatures cant change.
        }

        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "NodeLink for {0} ({1}) connecting {1} -> {2}", Item.Item?.Name, Item.Quality?.Name, SupplierNode.NodeID, ConsumerNode.NodeID);
    }

    public class NodeLinkController {
        private readonly NodeLink MyLink;

        internal NodeLinkController(NodeLink link) { MyLink = link; }

        public void Delete() => MyLink.MyGraph.DeleteLink(MyLink);

        public void SetRouting(LinkRouting routing) {
            if (MyLink.Routing == routing)
                return;
            MyLink.Routing = routing;
            MyLink.MyGraph.NotifyNodeMutated();
        }

        public void SetWaypoints(System.Collections.Generic.IReadOnlyList<System.Drawing.Point> waypoints) {
            if (System.Linq.Enumerable.SequenceEqual(MyLink.Waypoints, waypoints))
                return;
            MyLink.Waypoints = [.. waypoints];
            MyLink.MyGraph.NotifyNodeMutated();
        }

        public void SetTransport(TransportKind? transport) {
            if (transport is TransportKind kind && !TransportKinds.AllowedFor(MyLink.Item).Contains(kind))
                throw new ArgumentException($"{kind} transport is not allowed for {MyLink.Item.Item?.Name}.", nameof(transport));
            Change(MyLink.Transport == transport, () => MyLink.Transport = transport);
        }

        public void SetBelt(IBelt? belt) => Change(MyLink.Belt == belt, () => MyLink.Belt = belt);
        public void SetPump(IPump? pump) => Change(MyLink.Pump == pump, () => MyLink.Pump = pump);
        public void SetOwnBelt(bool ownBelt) => Change(MyLink.OwnBelt == ownBelt, () => MyLink.OwnBelt = ownBelt);
        public void SetStacked(bool stacked) => Change(MyLink.Stacked == stacked, () => MyLink.Stacked = stacked);

        public void SetFixedLanes(int? lanes) {
            int? value = lanes is int n ? Math.Clamp(n, 1, 999) : null;
            Change(MyLink.FixedLanes == value, () => MyLink.FixedLanes = value);
        }

        public void SetFixedPumps(int? pumps) {
            int? value = pumps is int n ? Math.Clamp(n, 1, 99) : null;
            Change(MyLink.FixedPumps == value, () => MyLink.FixedPumps = value);
        }

        private void Change(bool unchanged, Action apply) {
            if (unchanged)
                return;
            bool fixedBefore = MyLink.HasFixed;
            apply();
            MyLink.MyGraph.NotifyLogisticsChanged(fixedBefore || MyLink.HasFixed || ConsumerHasFixedInserters(), MyLink.SupplierNode, MyLink.ConsumerNode);
        }

        private bool ConsumerHasFixedInserters() =>
            MyLink.ConsumerNode is RecipeNode consumer && consumer.GetInputLogistics(MyLink.Item).FixedInserters is not null;

        public override string ToString() { return "C: " + MyLink.ToString(); }
    }
}
