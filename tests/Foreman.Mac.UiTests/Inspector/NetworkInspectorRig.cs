using Avalonia.Threading;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Mac.Canvas;
using Foreman.Mac.Views.Networks;
using Foreman.Mac.UiTests.support;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using System;
using System.Drawing;

namespace Foreman.Mac.UiTests.Inspector {
    internal sealed class NetworkInspectorRig : IDisposable {
        private readonly ShellFixture shell;
        private int nextRow;

        private NetworkInspectorRig(ShellFixture shell) => this.shell = shell;

        public MainWindow Window => shell.Window;
        public GraphViewer Viewer => shell.Window.GraphCanvas.Viewer;
        public ProductionGraph Graph => shell.Graph;
        public DataCache Cache => shell.Window.DataCache!;
        public Foreman.Mac.ViewModels.InspectorViewModel Vm => Window.ViewModel.Inspector;
        public NetworkSegmentView Body => Window.Inspector.NetworkSegmentControl;
        public NetworksListView List => Window.Inspector.NetworksListControl;
        public NetworkNodeSegmentView NodeBody => Window.Inspector.NetworkNodeSegmentControl;

        public static NetworkInspectorRig Open(bool withData = true) {
            ShellFixture shell = ShellFixture.Open();
            shell.Graph.SeedLogisticsDefaults(shell.Window.DataCache!, "transport-belt", null, "pump", TransportKind.Pipeline);
            ManualTaskScheduler.Defer(shell.Graph);
            var rig = new NetworkInspectorRig(shell);
            rig.Graph.NetworkFigures = withData ? Figures() : NetworkFigures.None;
            return rig;
        }

        public static NetworkFigures Figures() => new(
            new CargoWagonPrototype(new DataCache(false), "cargo-wagon", "cargo-wagon", 40),
            new FluidWagonPrototype(new DataCache(false), "fluid-wagon", "fluid-wagon", 50000),
            new RobotPrototype(new DataCache(false), "logistic-robot", "Logistic robot", 0.05) { Payload = 1, MaxEnergy = 1.5e6, EnergyPerTile = 5000, IdleWatts = 3000 },
            new RoboportPrototype(new DataCache(false), "roboport", "Roboport", 1e6) { ChargingStations = 4 }, null, true);

        public Network Train(string? name = null, double? roundTrip = 240) {
            Network network = Graph.CreateNetwork(NetworkKind.Train, name);
            if (roundTrip is not null)
                Viewer.Session.Editor.SetNetworkFigure(network.Id, roundTrip);
            return network;
        }

        public Network Bots(string? name = null, double? distance = 100) {
            Network network = Graph.CreateNetwork(NetworkKind.Bots, name);
            if (distance is not null)
                Viewer.Session.Editor.SetNetworkFigure(network.Id, distance);
            return network;
        }

        public ItemQualityPair Pair(string item) => new(Cache.Items[item], Cache.DefaultQuality!);

        public NodeId Node(Network network) => Viewer.Session.Editor.CreateNetworkNode(network.Id, new Point(0, 300 * nextRow++));

        public NetworkNode Domain(NodeId id) {
            Viewer.Session.TryGetDomainNode(id, out BaseNode? node);
            return (NetworkNode)node!;
        }

        public NodeLink Load(NodeId node, string item, double ratePerSec) {
            ItemQualityPair pair = Pair(item);
            NodeId supplier = Viewer.Session.Editor.CreateSupplierNode(pair, new Point(-400, 300 * nextRow++));
            return Link(supplier, node, pair, ratePerSec);
        }

        public NodeLink Unload(NodeId node, string item, double ratePerSec) {
            ItemQualityPair pair = Pair(item);
            NodeId consumer = Viewer.Session.Editor.CreateConsumerNode(pair, new Point(400, 300 * nextRow++));
            return Link(node, consumer, pair, ratePerSec);
        }

        public NodeLink UnloadWanting(NodeId node, string item, double ratePerSec, double wantedPerSec) {
            ItemQualityPair pair = Pair(item);
            NodeId consumer = Viewer.Session.Editor.CreateConsumerNode(pair, new Point(400, 300 * nextRow++));
            NodeLink link = Link(node, consumer, pair, ratePerSec);
            BaseNodeController controller = Viewer.Session.Editor.RequestNodeController(consumer)!;
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(wantedPerSec);
            return link;
        }

        public void Select(NodeId id) {
            Vm.IsPinned = true;
            Viewer.SetSelection([Viewer.NodeElementDictionary[id]]);
            Pump();
        }

        private NodeLink Link(NodeId supplier, NodeId consumer, ItemQualityPair pair, double ratePerSec) {
            LinkId id = Viewer.Session.Editor.CreateLink(supplier, consumer, pair);
            Viewer.Session.TryGetDomainLink(id, out NodeLink? link);
            link!.ThroughputPerSec = ratePerSec;
            return link;
        }

        public void Settle() {
            foreach (BaseNode node in Graph.Nodes)
                node.SolveState = NodeSolveState.Current;
            Graph.RecomputeLogistics();
            Pump();
        }

        public void Pump() {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }

        public void Show(Network network, bool fromList = true) {
            Vm.IsPinned = true;
            Vm.OpenNetwork(network, fromList);
            Pump();
        }

        public void Dispose() => shell.Dispose();
    }
}
