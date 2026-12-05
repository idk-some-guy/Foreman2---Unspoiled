using Foreman.DataCaching.DataTypes;
using Foreman.Models.Logistics;
using Foreman.Models.Nodes;
using Foreman.Models.Research;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.Models.Networks {
    public sealed class NetworkReport {
        private const double ShortTolerance = 1e-6;

        public static NetworkReport Empty { get; } = new([], [], [], []);

        private readonly Dictionary<Network, NetworkCount> networks;
        private readonly Dictionary<NetworkNode, NetworkNodeCount> nodes;
        private readonly Dictionary<NodeLink, NetworkLinkCount> links;
        private readonly Dictionary<RocketSiloNode, SiloCount> silos;

        private NetworkReport(Dictionary<Network, NetworkCount> networks, Dictionary<NetworkNode, NetworkNodeCount> nodes, Dictionary<NodeLink, NetworkLinkCount> links, Dictionary<RocketSiloNode, SiloCount> silos) {
            this.networks = networks;
            this.nodes = nodes;
            this.links = links;
            this.silos = silos;
        }

        public NetworkCount? For(Network network) => network is null ? null : networks.GetValueOrDefault(network);
        public NetworkNodeCount? For(NetworkNode node) => node is null ? null : nodes.GetValueOrDefault(node);
        public NetworkLinkCount? For(NodeLink link) => link is null ? null : links.GetValueOrDefault(link);
        public SiloCount? For(RocketSiloNode node) => node is null ? null : silos.GetValueOrDefault(node);

        public static NetworkReport Compute(ProductionGraph graph) {
            ArgumentNullException.ThrowIfNull(graph);
            NetworkFigures figures = graph.NetworkFigures;
            ResearchState research = graph.Research;
            Dictionary<NodeLink, double> shortByLink = ShortfallShares(graph);

            Dictionary<Network, NetworkCount> networkCounts = [];
            Dictionary<NetworkNode, NetworkNodeCount> nodeCounts = [];
            Dictionary<NodeLink, NetworkLinkCount> linkCounts = [];
            foreach (Network network in graph.Networks) {
                List<NetworkNode> members = [.. graph.MembersOf(network)];
                var flows = new Flows(members, shortByLink);
                NetworkCount count = CountNetwork(network, members, flows, figures, research);
                networkCounts[network] = count;
                foreach (NetworkNode member in members)
                    nodeCounts[member] = CountNode(member, network, count, shortByLink, figures, research);
                foreach (NetworkLinkCount linkCount in CountLinks(network, members, count, shortByLink, figures))
                    linkCounts[linkCount.Link] = linkCount;
            }

            Dictionary<RocketSiloNode, SiloCount> siloCounts = [];
            foreach (RocketSiloNode silo in graph.Nodes.OfType<RocketSiloNode>().Where(n => n.HasCargo))
                siloCounts[silo] = CountSilo(silo, figures);
            return new NetworkReport(networkCounts, nodeCounts, linkCounts, siloCounts);
        }

        private static Dictionary<NodeLink, double> ShortfallShares(ProductionGraph graph) {
            Dictionary<NodeLink, double> shares = [];
            foreach (BaseNode consumer in graph.Nodes)
                foreach (IGrouping<ItemQualityPair, NodeLink> group in consumer.InputLinks.GroupBy(l => l.Item)) {
                    List<NodeLink> pulled = [.. group.Where(l => l.SupplierNode is NetworkNode { Network: not null })];
                    if (pulled.Count == 0 || consumer.WantedInputPerSec(group.Key) is not double wanted)
                        continue;
                    double shortfall = wanted - group.Sum(l => l.ThroughputPerSec);
                    if (shortfall <= ShortTolerance)
                        continue;
                    foreach (NodeLink link in pulled)
                        shares[link] = shortfall / pulled.Count;
                }
            return shares;
        }

        private sealed class Flows {
            public Dictionary<ItemQualityPair, double> In { get; } = [];
            public Dictionary<ItemQualityPair, double> WantedOut { get; } = [];

            public Flows(IEnumerable<NetworkNode> members, Dictionary<NodeLink, double> shortByLink) {
                foreach (NetworkNode member in members) {
                    foreach (NodeLink link in member.InputLinks)
                        In[link.Item] = In.GetValueOrDefault(link.Item) + link.ThroughputPerSec;
                    foreach (NodeLink link in member.OutputLinks)
                        WantedOut[link.Item] = WantedOut.GetValueOrDefault(link.Item) + link.ThroughputPerSec + shortByLink.GetValueOrDefault(link);
                }
            }

            public IEnumerable<ItemQualityPair> Items => In.Keys.Concat(WantedOut.Keys).Distinct();
            public double RateOf(ItemQualityPair item) => Math.Max(In.GetValueOrDefault(item), WantedOut.GetValueOrDefault(item));
        }

        private static NetworkCount CountNetwork(Network network, List<NetworkNode> members, Flows flows, NetworkFigures figures, ResearchState research) {
            bool stale = members.Any(m => m.SolveState == NodeSolveState.Stale);
            bool never = !stale && members.Any(m => m.SolveState == NodeSolveState.NeverSolved);
            double moved = flows.Items.Sum(flows.RateOf);
            int? fixedCount = network.FixedCount;

            int? trains = null, cargoTrains = null, fluidTrains = null, robots = null, roboports = null, robotCargo = null;
            double wagonLoads = 0, stackCount = 0, fluidCapacity = 0;
            double? capacityLoads = null, capacityPerSec = null, flight = null, charge = null, speed = null, energy = null;
            int? required = null;

            if (network.Kind == NetworkKind.Train) {
                List<(double Rate, double Capacity, bool Fluid)> items = [.. flows.Items.Select(i => (flows.RateOf(i), NetworkMath.TrainCapacity(i, network.Wagons, figures.CargoWagon, figures.FluidWagon), i.Item is IFluid))];
                wagonLoads = items.Sum(i => NetworkMath.LoadsPerMinute(i.Rate, i.Capacity, network.Wagons));
                stackCount = figures.CargoWagon is null ? 0 : (double)network.Wagons * figures.CargoWagon.Slots;
                fluidCapacity = figures.FluidWagon is null ? 0 : network.Wagons * figures.FluidWagon.Capacity;
                if (figures.HasData && network.RoundTripSeconds is double roundTrip) {
                    cargoTrains = NetworkMath.Trains(roundTrip, items.Where(i => !i.Fluid).Select(i => (i.Rate, i.Capacity)));
                    fluidTrains = NetworkMath.Trains(roundTrip, items.Where(i => i.Fluid).Select(i => (i.Rate, i.Capacity)));
                    trains = cargoTrains + fluidTrains;
                    required = trains;
                    if (fixedCount is int fixedTrains) {
                        capacityLoads = fixedTrains * network.Wagons * 60 / roundTrip;
                        double raw = roundTrip * items.Where(i => i.Rate > 0 && i.Capacity > 0).Sum(i => i.Rate / i.Capacity);
                        if (raw > 0)
                            capacityPerSec = moved * fixedTrains / raw;
                    }
                }
            } else if (figures.HasData && network.FlightDistanceTiles is double distance && figures.Robot is IRobot robot) {
                flight = NetworkMath.FlightSeconds(distance, robot, research);
                speed = robot.SpeedTilesPerSecond * (1 + (research.RobotSpeed ?? 0));
                robotCargo = NetworkMath.RobotCargo(robot, research);
                energy = NetworkMath.EnergyPerTrip(distance, flight.Value, robot);
                if (figures.Roboport is IRoboport roboport) {
                    charge = NetworkMath.ChargeSeconds(energy.Value, roboport);
                    robots = NetworkMath.Robots(moved, robotCargo.Value, flight.Value, charge.Value);
                    roboports = NetworkMath.Roboports(moved, robotCargo.Value, energy.Value, roboport);
                    required = robots;
                    if (fixedCount is int fixedRobots && flight + charge > 0) {
                        capacityLoads = fixedRobots * 60 / (flight + charge);
                        capacityPerSec = fixedRobots * robotCargo / (flight + charge);
                    }
                }
            }

            bool over = fixedCount is int fixedValue && required is int needed && needed > fixedValue;
            int overBy = over ? required!.Value - fixedCount!.Value : 0;
            return new NetworkCount(network, figures.HasData, stale, never, wagonLoads, trains, cargoTrains, fluidTrains, capacityLoads, flight, charge, speed, robotCargo,
                energy, robots, roboports, moved, capacityPerSec, over, overBy, stackCount, fluidCapacity);
        }

        private static NetworkNodeCount CountNode(NetworkNode node, Network network, NetworkCount networkCount, Dictionary<NodeLink, double> shortByLink, NetworkFigures figures, ResearchState research) {
            List<NetworkItemCount> items = [];
            foreach (IGrouping<ItemQualityPair, NodeLink> group in node.InputLinks.GroupBy(l => l.Item))
                items.Add(CountItem(node, network, networkCount, group.Key, true, group.Sum(l => l.ThroughputPerSec), 0, 0, figures, research));
            foreach (IGrouping<ItemQualityPair, NodeLink> group in node.OutputLinks.GroupBy(l => l.Item))
                items.Add(CountItem(node, network, networkCount, group.Key, false, 0, group.Sum(l => l.ThroughputPerSec), group.Sum(l => shortByLink.GetValueOrDefault(l)), figures, research));
            return new NetworkNodeCount(node, items, items.Sum(i => i.Stations), items.Any(i => i.IsShort));
        }

        private static NetworkItemCount CountItem(NetworkNode node, Network network, NetworkCount networkCount, ItemQualityPair item, bool loading, double inPerSec, double outPerSec, double shortPerSec,
            NetworkFigures figures, ResearchState research) {
            double wantedOut = outPerSec + shortPerSec;
            double rate = loading ? inPerSec : wantedOut;
            bool isShort = shortPerSec > ShortTolerance;
            double capacity = 0, fill = 0, loads = 0;
            int stations = 0;
            if (network.Kind == NetworkKind.Train) {
                capacity = NetworkMath.TrainCapacity(item, network.Wagons, figures.CargoWagon, figures.FluidWagon);
                bool fluid = item.Item is IFluid;
                double unitRate = fluid ? node.EffectiveStationPump?.UnitsPerSecond ?? 0
                    : node.EffectiveStationInserter is IInserter inserter ? LogisticsMath.InserterRate(inserter, research, false) : 0;
                fill = NetworkMath.FillSeconds(capacity, unitRate, fluid ? node.PumpsPerWagon : node.InsertersPerWagon, network.Wagons);
                stations = NetworkMath.Stations(fill, rate, capacity);
                loads = NetworkMath.LoadsPerMinute(loading ? inPerSec : outPerSec, capacity, network.Wagons);
            }
            return new NetworkItemCount(item, loading, inPerSec, outPerSec, loading ? 0 : wantedOut, loads, stations, fill, isShort, isShort && networkCount.IsOverConstrained);
        }

        private static IEnumerable<NetworkLinkCount> CountLinks(Network network, List<NetworkNode> members, NetworkCount networkCount, Dictionary<NodeLink, double> shortByLink, NetworkFigures figures) {
            List<NodeLink> all = [.. members.SelectMany(m => m.InputLinks.Concat(m.OutputLinks))];
            double total = all.Sum(l => l.ThroughputPerSec + shortByLink.GetValueOrDefault(l));
            foreach (NodeLink link in all) {
                double shortPerSec = shortByLink.GetValueOrDefault(link);
                double rate = link.ThroughputPerSec + shortPerSec;
                double loads = network.Kind == NetworkKind.Train
                    ? NetworkMath.LoadsPerMinute(rate, NetworkMath.TrainCapacity(link.Item, network.Wagons, figures.CargoWagon, figures.FluidWagon), network.Wagons)
                    : 0;
                int? share = network.Kind == NetworkKind.Bots && networkCount.Robots is int robots && total > 0 ? (int)Math.Round(robots * rate / total) : null;
                yield return new NetworkLinkCount(link, network, loads, share, shortPerSec);
            }
        }

        private static SiloCount CountSilo(RocketSiloNode silo, NetworkFigures figures) {
            List<CargoCount> cargo = [];
            double wantedRockets = 0;
            foreach (ItemQualityPair item in silo.CargoItems) {
                double received = silo.InputLinks.Where(l => l.Item == item).Sum(l => l.ThroughputPerSec);
                double wanted = silo.WantedInputPerSec(item) is double target && target - received > ShortTolerance ? target : received;
                int perRocket = silo.ItemsPerRocket(item);
                if (perRocket > 0)
                    wantedRockets += wanted / perRocket;
                cargo.Add(new CargoCount(item, received, wanted, perRocket, item.Item is IItem value ? value.Weight : 0, wanted > received));
            }

            double wantedPerMinute = wantedRockets * 60, cycle = silo.CycleSeconds;
            int count = SiloMath.Silos(wantedPerMinute, cycle);
            int? fixedSilos = silo.RateType == RateType.Manual && silo.DesiredSetValue > 0 ? LogisticsMath.CeilSnapped(silo.DesiredSetValue) : null;
            bool over = fixedSilos is int fixedCount && wantedPerMinute * cycle / 60 > fixedCount;
            return new SiloCount(silo, figures.HasData && figures.RocketLiftWeight is not null, silo.RocketsPerSecond * 60, wantedPerMinute, silo.CraftSecondsPerRocket, silo.LaunchSeconds,
                silo.TypedLaunchSeconds is not null, cycle, silo.Silo.CraftsDuringLaunch, wantedPerMinute * cycle / 60, count, fixedSilos, over, over ? count - fixedSilos!.Value : 0, cargo);
        }
    }
}
