using Foreman;
using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace Foreman.Core.Tests.Networks {
    [TestClass]
    public class NetworkReportTests : ForemanTestBase {
        private static NetworkFigures Figures() => new(
            TestPrototypeFactory.CargoWagon(40), TestPrototypeFactory.FluidWagon(50000),
            TestPrototypeFactory.Robot("logistic-robot", 3), TestPrototypeFactory.Roboport("roboport", 1e6, 4), 1_000_000, true);

        private sealed class Rig {
            public GraphBuilder.BuiltData Data = null!;
            public ProductionGraph Graph => Data.Graph;
            public Network Network = null!;
            public NetworkNode Loader = null!;
            public NetworkNode Unloader = null!;

            public static Rig Train(double? roundTrip = 160, params string[] items) {
                GraphBuilder builder = GraphBuilder.Create();
                GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
                GraphBuilder.NetworkMemberBuilder loader = network.Node();
                GraphBuilder.NetworkMemberBuilder unloader = network.Node();
                foreach (string item in items.DefaultIfEmpty("plate")) {
                    builder.Link(builder.Supply(item), loader);
                    builder.Link(unloader, builder.Consumer(item));
                }
                var rig = new Rig { Data = builder.Build() };
                rig.Network = network.Built!;
                rig.Loader = (NetworkNode)loader.BuiltNode;
                rig.Unloader = (NetworkNode)unloader.BuiltNode;
                rig.Graph.NetworkFigures = Figures();
                rig.Graph.SetNetworkFigure(rig.Network, roundTrip);
                foreach (ItemPrototype item in rig.Data.Cache.Items.Values.OfType<ItemPrototype>())
                    item.StackSize = 100;
                rig.Loader.StationInserter = TestPrototypeFactory.Inserter("fast-inserter", 0.04);
                rig.Unloader.StationInserter = TestPrototypeFactory.Inserter("fast-inserter", 0.04);
                return rig;
            }

            public void Flow(double perSec) {
                foreach (NodeLink link in Graph.NodeLinks)
                    link.ThroughputPerSec = perSec;
                Graph.RecomputeLogistics();
            }

            public NetworkCount Count => Graph.NetworkCounts.For(Network)!;
        }

        [TestMethod]
        public void Report_NullRoundTrip_LoadsOnly() {
            Rig rig = Rig.Train(null);
            rig.Flow(10);

            NetworkCount count = rig.Count;
            Assert.IsNull(count.Trains);
            Assert.IsNull(count.CargoTrains);
            Assert.AreEqual(0.15, count.WagonLoadsPerMinute, 1e-9);
            Assert.AreEqual(1, rig.Graph.NetworkCounts.For(rig.Loader)!.Stations);
            Assert.AreEqual(0.15, rig.Graph.NetworkCounts.For(rig.Loader)!.Items.Single().LoadsPerMinute, 1e-9);
        }

        [TestMethod]
        public void Report_Trains_FromWantedRates() {
            Rig rig = Rig.Train();
            rig.Flow(150);

            Assert.AreEqual(2, rig.Count.Trains);
            Assert.AreEqual(2, rig.Count.CargoTrains);
            Assert.AreEqual(0, rig.Count.FluidTrains);
            Assert.AreEqual(150, rig.Count.MovedPerSec, 1e-9);
            Assert.AreEqual(160, rig.Count.StackCount, 1e-9);
        }

        [TestMethod]
        public void Report_MixedCargoAndFluid() {
            Rig rig = Rig.Train(160, "plate");
            var water = new ItemQualityPair(TestDataCacheHelper.GetOrCreateFluid(rig.Data.Cache, new SubgroupPrototype(rig.Data.Cache, "§§test:fluids", "z"), "water"), rig.Data.Quality);
            BaseNode source = rig.Graph.CreateSupplierNode(water, System.Drawing.Point.Empty);
            NodeLink link = rig.Graph.CreateLink(source, rig.Loader, water);
            rig.Flow(50);
            link.ThroughputPerSec = 1000;
            rig.Graph.RecomputeLogistics();

            Assert.AreEqual(1, rig.Count.CargoTrains);
            Assert.AreEqual(1, rig.Count.FluidTrains);
            Assert.AreEqual(2, rig.Count.Trains);
        }

        [TestMethod]
        public void Report_StationSumOnNode() {
            Rig rig = Rig.Train(160, "plate", "gear");
            rig.Flow(150);

            NetworkNodeCount node = rig.Graph.NetworkCounts.For(rig.Loader)!;
            Assert.AreEqual(2, node.Items.Count);
            Assert.IsTrue(node.Items.All(i => i.Loading));
            Assert.AreEqual(node.Items.Sum(i => i.Stations), node.Stations);
            Assert.AreEqual(4, node.Stations);
        }

        [TestMethod]
        public void Report_ShortageOnPullingLink() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = network.Node();
            GraphBuilder.NetworkMemberBuilder b = network.Node();
            builder.Link(builder.Supply("plate").Target(6), a);
            GraphBuilder.SingletonNodeBuilder manual = builder.Consumer("plate").Target(10);
            builder.Link(b, manual);
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.NetworkFigures = Figures();
            data.Solve();
            data.Graph.RecomputeLogistics();

            NetworkReport report = data.Graph.NetworkCounts;
            NodeLink link = manual.BuiltNode.InputLinks.Single();
            Assert.AreEqual(4, report.For(link)!.ShortPerSec, 1e-6);
            NetworkNodeCount unloader = report.For((NetworkNode)b.BuiltNode)!;
            Assert.IsTrue(unloader.Items.Single().IsShort);
            Assert.IsTrue(unloader.IsShort);
            Assert.AreEqual(10, unloader.Items.Single().WantedOutPerSec, 1e-6);
            Assert.AreEqual(6, unloader.Items.Single().OutPerSec, 1e-6);
            Assert.AreEqual(report.For((NetworkNode)a.BuiltNode)!.Items.Single().LoadsPerMinute, unloader.Items.Single().LoadsPerMinute, 1e-9);
            Assert.IsFalse(report.For((NetworkNode)a.BuiltNode)!.IsShort);
        }

        [TestMethod]
        public void Report_ShortageRaisesTrainCountFromWantedRate() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = network.Node();
            GraphBuilder.NetworkMemberBuilder b = network.Node();
            builder.Link(builder.Supply("plate").Target(6), a);
            GraphBuilder.SingletonNodeBuilder manual = builder.Consumer("plate").Target(10);
            builder.Link(b, manual);
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.NetworkFigures = Figures();
            data.Graph.SetNetworkFigure(network.Built!, 2400);
            foreach (ItemPrototype item in data.Cache.Items.Values.OfType<ItemPrototype>())
                item.StackSize = 100;
            data.Solve();
            data.Graph.RecomputeLogistics();

            NetworkCount count = data.Graph.NetworkCounts.For(network.Built!)!;
            Assert.AreEqual(10, count.MovedPerSec, 1e-6);
            Assert.AreEqual(2, count.Trains);
        }

        [TestMethod]
        public void Report_InserterCappedConsumer_IsNotShort() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = network.Node();
            GraphBuilder.NetworkMemberBuilder b = network.Node();
            builder.Link(builder.Supply("Ore"), a);
            GraphBuilder.RecipeBuilder recipe = builder.Recipe().Input("Ore", 7.5f).Output("Plate", 1);
            builder.Link(b, recipe, builder.Consumer("Plate"));
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.NetworkFigures = Figures();
            data.Graph.DefaultInserter = TestPrototypeFactory.Inserter("fast-inserter", 0.04);
            var controller = (RecipeNodeController)recipe.BuiltNode.Controller;
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(8);
            controller.SetInputFixedInserters(((RecipeNode)recipe.BuiltNode).ItemInputs.Single(), 2);
            data.Solve();
            data.Graph.RecomputeLogistics();

            NetworkReport report = data.Graph.NetworkCounts;
            NodeLink link = recipe.BuiltNode.InputLinks.Single();
            Assert.AreEqual(40, link.ThroughputPerSec, 1e-6);
            Assert.AreEqual(0, report.For(link)!.ShortPerSec);
            NetworkItemCount item = report.For((NetworkNode)b.BuiltNode)!.Items.Single();
            Assert.IsFalse(item.IsShort);
            Assert.AreEqual(40, item.WantedOutPerSec, 1e-6);
        }

        [TestMethod]
        public void Report_InserterCappedSiloCargo_IsNotShort() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = network.Node();
            GraphBuilder.NetworkMemberBuilder b = network.Node();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            foreach (string name in new[] { "rocket-fuel", "low-density-structure", "processing-unit" })
                builder.Link(builder.Supply(name), silo);
            builder.Link(builder.Supply("plate"), a);
            builder.Link(b, silo);
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.DefaultInserter = TestPrototypeFactory.Inserter("fast-inserter", 0.04);
            var controller = (RocketSiloNodeController)silo.BuiltNode.Controller;
            controller.SetCargoRate(silo.Pair("plate"), new CargoRate(RateType.Manual, 100));
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(1);
            controller.SetInputFixedInserters(silo.Pair("rocket-fuel"), 1);
            data.Solve();
            data.Graph.RecomputeLogistics();

            NetworkReport report = data.Graph.NetworkCounts;
            NodeLink link = silo.BuiltNode.InputLinks.Single(l => l.Item == silo.Pair("plate"));
            Assert.AreEqual(5, link.ThroughputPerSec, 1e-6);
            Assert.AreEqual(0, report.For(link)!.ShortPerSec);
            CargoCount cargo = report.For(silo.BuiltNode)!.Cargo.Single();
            Assert.IsFalse(cargo.IsShort);
            Assert.AreEqual(5, cargo.WantedPerSec, 1e-6);
        }

        [TestMethod]
        public void Report_AutoConsumer_NeverShort() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = network.Node();
            GraphBuilder.NetworkMemberBuilder b = network.Node();
            builder.Link(builder.Supply("plate").Target(6), a);
            GraphBuilder.SingletonNodeBuilder consumer = builder.Consumer("plate");
            builder.Link(b, consumer);
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.NetworkFigures = Figures();
            data.Solve();
            data.Graph.RecomputeLogistics();

            NetworkReport report = data.Graph.NetworkCounts;
            Assert.AreEqual(0, report.For(consumer.BuiltNode.InputLinks.Single())!.ShortPerSec);
            Assert.IsFalse(report.For((NetworkNode)b.BuiltNode)!.IsShort);
        }

        [TestMethod]
        public void Report_Robots_FromDistance() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Bots, "Bots");
            GraphBuilder.NetworkMemberBuilder a = network.Node();
            GraphBuilder.NetworkMemberBuilder b = network.Node();
            builder.Link(builder.Supply("plate"), a);
            builder.Link(b, builder.Consumer("plate"));
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.NetworkFigures = Figures();
            data.Graph.SetNetworkFigure(network.Built!, 60);
            foreach (NodeLink link in data.Graph.NodeLinks)
                link.ThroughputPerSec = 10;
            data.Graph.RecomputeLogistics();

            NetworkCount count = data.Graph.NetworkCounts.For(network.Built!)!;
            Assert.AreEqual(408, count.Robots);
            Assert.AreEqual(2, count.Roboports);
            Assert.AreEqual(40, count.FlightSeconds!.Value, 1e-9);
            Assert.AreEqual(0.72, count.ChargeSeconds!.Value, 1e-9);
            Assert.AreEqual(720000, count.EnergyPerTrip!.Value, 1e-6);
            Assert.AreEqual(3, count.SpeedTilesPerSecond!.Value, 1e-9);
            Assert.AreEqual(1, count.RobotCargo);
            Assert.IsNull(count.Trains);
        }

        [TestMethod]
        public void Report_Robots_NoRoboport_Null() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Bots, "Bots");
            GraphBuilder.NetworkMemberBuilder a = network.Node();
            builder.Link(builder.Supply("plate"), a);
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.NetworkFigures = new NetworkFigures(null, null, TestPrototypeFactory.Robot("logistic-robot", 3), null, 1_000_000, true);
            data.Graph.SetNetworkFigure(network.Built!, 60);
            data.Graph.NodeLinks.Single().ThroughputPerSec = 10;
            data.Graph.RecomputeLogistics();

            NetworkCount count = data.Graph.NetworkCounts.For(network.Built!)!;
            Assert.IsNull(count.Robots);
            Assert.IsNull(count.Roboports);
        }

        [TestMethod]
        public void Report_FixedTrains_OverConstrained() {
            Rig rig = Rig.Train();
            rig.Graph.SetNetworkFixed(rig.Network, 1);
            rig.Flow(150);

            Assert.IsTrue(rig.Count.IsOverConstrained);
            Assert.AreEqual(1, rig.Count.OverBy);
            Assert.AreEqual(100, rig.Count.CapacityPerSec!.Value, 1e-9);
            Assert.AreEqual(1.5, rig.Count.CapacityLoadsPerMinute!.Value, 1e-9);
        }

        [TestMethod]
        public void Report_SiloCounts() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            foreach (string name in new[] { "rocket-fuel", "low-density-structure", "processing-unit" })
                builder.Link(builder.Supply(name), silo);
            builder.Link(builder.Supply("plate"), silo);
            GraphBuilder.BuiltData data = builder.Build();
            ((RocketSiloNodeController)silo.BuiltNode.Controller).SetCargoRate(silo.Pair("plate"), new CargoRate(RateType.Manual, 10));
            data.Solve();
            data.Graph.RecomputeLogistics();

            SiloCount count = data.Graph.NetworkCounts.For(silo.BuiltNode)!;
            Assert.IsTrue(count.HasData);
            Assert.AreEqual(0.6, count.RocketsPerMinute, 1e-6);
            Assert.AreEqual(0.6, count.WantedRocketsPerMinute, 1e-6);
            Assert.AreEqual(150, count.CycleSeconds, 1e-9);
            Assert.AreEqual(2, count.Silos);
            Assert.AreEqual(1000, count.Cargo[0].ItemsPerRocket);
            Assert.IsFalse(count.Cargo[0].IsShort);
            Assert.IsFalse(count.IsOverConstrained);
        }

        [TestMethod]
        public void Report_SiloFixed_OverConstrained() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            foreach (string name in new[] { "rocket-fuel", "low-density-structure", "processing-unit" })
                builder.Link(builder.Supply(name), silo);
            builder.Link(builder.Supply("plate"), silo);
            GraphBuilder.BuiltData data = builder.Build();
            var controller = (RocketSiloNodeController)silo.BuiltNode.Controller;
            controller.SetCargoRate(silo.Pair("plate"), new CargoRate(RateType.Manual, 10));
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(1);
            data.Solve();
            data.Graph.RecomputeLogistics();

            SiloCount count = data.Graph.NetworkCounts.For(silo.BuiltNode)!;
            Assert.AreEqual(1, count.FixedSilos);
            Assert.IsTrue(count.IsOverConstrained);
            Assert.AreEqual(1, count.OverBy);
            Assert.IsTrue(count.Cargo[0].IsShort);
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(3)]
        [DataRow(7)]
        [DataRow(23)]
        public void Report_SiloFixed_AutoCargoAtTheCap_IsNotOverConstrained(int silos) {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            foreach (string name in new[] { "rocket-fuel", "low-density-structure", "processing-unit" })
                builder.Link(builder.Supply(name), silo);
            builder.Link(builder.Supply("plate"), silo);
            GraphBuilder.BuiltData data = builder.Build();
            var controller = (RocketSiloNodeController)silo.BuiltNode.Controller;
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(silos);
            data.Graph.PullOutputNodes = true;
            data.Solve();
            data.Graph.RecomputeLogistics();

            SiloCount count = data.Graph.NetworkCounts.For(silo.BuiltNode)!;
            Assert.AreEqual(silos, count.FixedSilos);
            Assert.AreEqual(silos, count.Silos);
            Assert.IsFalse(count.IsOverConstrained);
            Assert.AreEqual(0, count.OverBy);
        }

        [TestMethod]
        public void Report_Version2_NoCounts() {
            Rig rig = Rig.Train();
            rig.Graph.NetworkFigures = NetworkFigures.None;
            rig.Flow(10);

            Assert.IsFalse(rig.Count.HasData);
            Assert.IsNull(rig.Count.Trains);
            Assert.IsNull(rig.Count.Robots);
        }

        [TestMethod]
        public void Report_Version2_SiloHasNoData() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            foreach (string name in new[] { "rocket-fuel", "low-density-structure", "processing-unit" })
                builder.Link(builder.Supply(name), silo);
            builder.Link(builder.Supply("plate"), silo);
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.NetworkFigures = NetworkFigures.None;
            data.Graph.RecomputeLogistics();

            SiloCount? count = data.Graph.NetworkCounts.For(silo.BuiltNode);
            Assert.IsNotNull(count);
            Assert.IsFalse(count.HasData);
        }

        [TestMethod]
        public void Report_NeverSolvedAndStale() {
            Rig rig = Rig.Train();
            rig.Flow(10);
            Assert.IsTrue(rig.Count.NeverSolved);
            Assert.IsFalse(rig.Count.Stale);

            foreach (BaseNode node in rig.Graph.Nodes) {
                node.SolveState = NodeSolveState.Current;
                node.MarkSolveStale();
            }
            rig.Graph.RecomputeLogistics();

            Assert.IsTrue(rig.Count.Stale);
            Assert.IsFalse(rig.Count.NeverSolved);
            Assert.AreEqual(1, rig.Count.CargoTrains);
        }

        [TestMethod]
        public void Report_IsFreshWhenLogisticsUpdatedFires() {
            Rig rig = Rig.Train();
            NetworkCount? seen = null;
            rig.Graph.LogisticsUpdated += (_, _) => seen = rig.Graph.NetworkCounts.For(rig.Network);
            rig.Flow(150);

            Assert.AreEqual(2, seen?.Trains);
        }

        [TestMethod]
        public void Report_UnknownNetwork_IsNull() {
            Assert.IsNull(NetworkReport.Empty.For((Network)null!));
            Assert.IsNull(NetworkReport.Empty.For((NodeLink)null!));
        }
    }
}
