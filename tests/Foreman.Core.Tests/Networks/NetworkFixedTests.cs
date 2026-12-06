using Foreman;
using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.Models.Research;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace Foreman.Core.Tests.Networks {
    [TestClass]
    public class NetworkFixedTests : ForemanTestBase {
        private sealed class Rig {
            public GraphBuilder.BuiltData Data = null!;
            public Network Network = null!;
            public GraphBuilder.SingletonNodeBuilder Consumer = null!;
            public ProductionGraph Graph => Data.Graph;
            public NetworkCount Count => Graph.NetworkCounts.For(Network)!;

            public static Rig Create(NetworkKind kind, double? figure, int? fixedCount, float consumerRate, NetworkFigures? figures = null) {
                GraphBuilder builder = GraphBuilder.Create();
                GraphBuilder.NetworkBuilder network = builder.Network(kind, "Main");
                GraphBuilder.NetworkMemberBuilder a = network.Node();
                GraphBuilder.NetworkMemberBuilder b = network.Node();
                builder.Link(builder.Supply("plate"), a);
                GraphBuilder.SingletonNodeBuilder consumer = builder.Consumer("plate").Target(consumerRate);
                builder.Link(b, consumer);
                var rig = new Rig { Data = builder.Build(), Network = network.Built!, Consumer = consumer };
                rig.Graph.NetworkFigures = figures ?? Figures();
                foreach (ItemPrototype item in rig.Data.Cache.Items.Values.OfType<ItemPrototype>())
                    item.StackSize = 100;
                rig.Graph.SetNetworkFigure(rig.Network, figure);
                if (fixedCount is int count)
                    rig.Graph.SetNetworkFixed(rig.Network, count);
                rig.Data.Solve();
                rig.Graph.RecomputeLogistics();
                return rig;
            }

            public double Flow => Consumer.BuiltNode.InputLinks.Single().ThroughputPerSec;
        }

        private static NetworkFigures Figures() => new(
            TestPrototypeFactory.CargoWagon(40), TestPrototypeFactory.FluidWagon(50000),
            TestPrototypeFactory.Robot("logistic-robot", 3), TestPrototypeFactory.Roboport("roboport", 1e6, 4), 1_000_000, true);

        [TestMethod]
        public void FixedTrains_CapsAndReports() {
            Rig rig = Rig.Create(NetworkKind.Train, 240, 1, 100);

            Assert.AreEqual(66.67, rig.Flow, 1e-2);
            Assert.IsTrue(rig.Consumer.BuiltNode.ManualRateNotMet());
            Assert.AreEqual(2, rig.Count.Trains);
            Assert.IsTrue(rig.Count.IsOverConstrained);
            Assert.AreEqual(1, rig.Count.OverBy);
            Assert.IsTrue(rig.Graph.NetworkCounts.For(rig.Graph.MembersOf(rig.Network).Last())!.Items.Single().CausedByFixed);
            Assert.AreEqual(1, rig.Count.CapacityLoadsPerMinute!.Value, 1e-9);
            Assert.AreEqual(1.5, rig.Count.WagonLoadsPerMinute, 1e-9);
            Assert.AreEqual(33.33, rig.Graph.NetworkCounts.For(rig.Consumer.BuiltNode.InputLinks.Single())!.ShortPerSec, 1e-2);
        }

        [TestMethod]
        public void FixedTrains_Satisfied_NoConflict() {
            Rig rig = Rig.Create(NetworkKind.Train, 240, 1, 10);

            Assert.AreEqual(10, rig.Flow, 1e-6);
            Assert.IsFalse(rig.Count.IsOverConstrained);
        }

        [TestMethod]
        public void FixedTrains_NullRoundTrip_NoCap() {
            Rig rig = Rig.Create(NetworkKind.Train, null, 1, 100);

            Assert.AreEqual(100, rig.Flow, 1e-6);
        }

        [TestMethod]
        public void FixedRobots_CapsAndReports() {
            Rig rig = Rig.Create(NetworkKind.Bots, 60, 100, 10);

            Assert.AreEqual(2.456, rig.Flow, 1e-3);
            Assert.IsTrue(rig.Count.IsOverConstrained);
            Assert.AreEqual(308, rig.Count.OverBy);
            Assert.IsTrue(rig.Consumer.BuiltNode.ManualRateNotMet());
        }

        [TestMethod]
        public void FixedSilos_CapsRockets() {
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

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            SiloCount count = data.Graph.NetworkCounts.For(silo.BuiltNode)!;
            Assert.AreEqual(150, count.CycleSeconds, 1e-9);
            Assert.AreEqual(6.667, silo.BuiltNode.InputLinks.Single(l => l.Item == silo.Pair("plate")).ThroughputPerSec, 1e-3);
            Assert.AreEqual(0.4, count.RocketsPerMinute, 1e-6);
            Assert.IsTrue(count.Cargo[0].IsShort);
            Assert.IsTrue(count.IsOverConstrained);
            Assert.AreEqual(1, count.OverBy);
            Assert.AreEqual(3.333, silo.BuiltNode.InputLinks.Single(l => l.Item == silo.Pair("rocket-fuel")).ThroughputPerSec, 1e-3);
        }

        [TestMethod]
        public void FixedSilos_NoCargo_IsTarget() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo();
            foreach (string name in new[] { "rocket-fuel", "low-density-structure", "processing-unit" })
                builder.Link(builder.Supply(name), silo);
            builder.Link(silo, builder.Consumer("rocket-part"));
            GraphBuilder.BuiltData data = builder.Build();
            var controller = (RocketSiloNodeController)silo.BuiltNode.Controller;
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(2);
            data.Solve();

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.AreEqual(2, silo.BuiltNode.ActualSetValue, 1e-6);
        }

        [TestMethod]
        public void ResearchChange_RobotSpeed_Resolves() {
            Rig rig = Rig.Create(NetworkKind.Bots, 60, 100, 10);
            double before = rig.Flow;
            int solves = 0;
            rig.Graph.SolveEnded += (_, _) => solves++;

            rig.Graph.Research = rig.Graph.Research.WithValue(ResearchField.RobotSpeed, 0.35);

            Assert.AreEqual(1, solves);
            Assert.IsTrue(rig.Flow > before + 0.1);
        }

        [TestMethod]
        public void FixedCap_NeverInfeasible() {
            foreach (Rig rig in new[] {
                Rig.Create(NetworkKind.Train, 240, 1, 100),
                Rig.Create(NetworkKind.Bots, 60, 1, 100),
                Rig.Create(NetworkKind.Train, 240, 1, 10),
            })
                Assert.AreEqual(0, rig.Graph.LastSolveFailures.Count);
        }

        [TestMethod]
        public void NoData_NoCap() {
            Rig rig = Rig.Create(NetworkKind.Train, 240, 1, 100, NetworkFigures.None);

            Assert.AreEqual(100, rig.Flow, 1e-6);
        }
    }
}
