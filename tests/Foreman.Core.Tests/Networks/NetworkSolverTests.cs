using Foreman;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace Foreman.Core.Tests.Networks {
    [TestClass]
    public class NetworkSolverTests : ForemanTestBase {
        private static double InFlow(GraphBuilder.ProductionNodeBuilder node) => node.BuiltNode.InputLinks.Sum(l => l.ThroughputPerSec);
        private static double OutFlow(GraphBuilder.ProductionNodeBuilder node) => node.BuiltNode.OutputLinks.Sum(l => l.ThroughputPerSec);

        [TestMethod]
        public void TwoNodes_Balance() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = network.Node();
            GraphBuilder.NetworkMemberBuilder b = network.Node();
            GraphBuilder.SingletonNodeBuilder supplier = builder.Supply("Plate");
            builder.Link(supplier, a);
            builder.Link(b, builder.Consumer("Plate").Target(10));
            GraphBuilder.BuiltData data = builder.Build();
            data.Solve();

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.AreEqual(10, InFlow(a), 1e-6);
            Assert.AreEqual(10, OutFlow(b), 1e-6);
            Assert.AreEqual(10, data.SupplyRate("Plate"), 1e-6);
        }

        [TestMethod]
        public void ThreeNodes_TwoInputsOneOutput() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = network.Node();
            GraphBuilder.NetworkMemberBuilder b = network.Node();
            GraphBuilder.NetworkMemberBuilder c = network.Node();
            builder.Link(builder.Supply("Plate").Target(4), a);
            builder.Link(builder.Supply("Plate"), b);
            builder.Link(c, builder.Consumer("Plate").Target(10));
            GraphBuilder.BuiltData data = builder.Build();
            data.Solve();

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.AreEqual(10, InFlow(a) + InFlow(b), 1e-6);
            Assert.AreEqual(10, OutFlow(c), 1e-6);
            Assert.AreEqual(4, InFlow(a), 1e-6);
            Assert.AreEqual(6, InFlow(b), 1e-6);
        }

        [TestMethod]
        public void UnfedPuller_Manual_MissesTarget() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = network.Node();
            GraphBuilder.NetworkMemberBuilder b = network.Node();
            builder.Link(builder.Supply("Plate"), a);
            GraphBuilder.SingletonNodeBuilder consumer = builder.Consumer("Plate").Target(10);
            builder.Link(b, consumer);
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.DeleteLink(a.BuiltNode.InputLinks.Single());
            data.Solve();

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.AreEqual(0, consumer.BuiltNode.ActualRatePerSec, 1e-6);
            Assert.IsTrue(consumer.BuiltNode.ManualRateNotMet());
        }

        [TestMethod]
        public void UnfedPuller_Auto_IsZero() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = network.Node();
            GraphBuilder.NetworkMemberBuilder b = network.Node();
            builder.Link(builder.Supply("Plate"), a);
            GraphBuilder.RecipeBuilder recipe = builder.Recipe().Input("Plate", 1).Output("Gear", 1);
            builder.Link(b, recipe);
            builder.Link(recipe, builder.Consumer("Gear"));
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.DeleteLink(a.BuiltNode.InputLinks.Single());
            data.Solve();

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.AreEqual(0, recipe.BuiltNode.ActualRatePerSec, 1e-6);
        }

        [TestMethod]
        public void TwoNetworks_StaySeparate() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder first = builder.Network(NetworkKind.Train, "First");
            GraphBuilder.NetworkBuilder second = builder.Network(NetworkKind.Train, "Second");
            GraphBuilder.NetworkMemberBuilder firstIn = first.Node();
            GraphBuilder.NetworkMemberBuilder firstOut = first.Node();
            GraphBuilder.NetworkMemberBuilder secondIn = second.Node();
            GraphBuilder.NetworkMemberBuilder secondOut = second.Node();
            builder.Link(builder.Supply("Plate").Target(5), firstIn);
            builder.Link(firstOut, builder.Consumer("Plate"));
            builder.Link(builder.Supply("Plate").Target(3), secondIn);
            GraphBuilder.SingletonNodeBuilder secondConsumer = builder.Consumer("Plate").Target(8);
            builder.Link(secondOut, secondConsumer);
            GraphBuilder.BuiltData data = builder.Build();
            data.Solve();

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.AreEqual(5, InFlow(firstIn), 1e-6);
            Assert.AreEqual(5, OutFlow(firstOut), 1e-6);
            Assert.AreEqual(3, InFlow(secondIn), 1e-6);
            Assert.AreEqual(3, OutFlow(secondOut), 1e-6);
            Assert.IsTrue(secondConsumer.BuiltNode.ManualRateNotMet());
        }

        [TestMethod]
        public void NetworklessNode_MovesNothing() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder feeder = network.Node();
            GraphBuilder.NetworkMemberBuilder member = network.Node();
            builder.Link(builder.Supply("Plate"), feeder);
            GraphBuilder.SingletonNodeBuilder consumer = builder.Consumer("Plate").Target(10);
            builder.Link(member, consumer);
            GraphBuilder.BuiltData data = builder.Build();
            ((NetworkNode)member.BuiltNode).Network = null;
            data.Graph.NotifyLogisticsChanged(true, member.BuiltNode);
            data.Solve();

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.AreEqual(0, consumer.BuiltNode.ActualRatePerSec, 1e-6);
            Assert.IsTrue(consumer.BuiltNode.ManualRateNotMet());
        }

        [TestMethod]
        public void Surplus_ShowsOverproductionOnFeeder() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = network.Node();
            GraphBuilder.NetworkMemberBuilder b = network.Node();
            GraphBuilder.RecipeBuilder recipe = builder.Recipe().Input("Ore", 1).Output("Plate", 1).SetTarget(10);
            builder.Link(builder.Supply("Ore"), recipe, a);
            builder.Link(b, builder.Consumer("Plate").Target(4));
            GraphBuilder.BuiltData data = builder.Build();
            data.Solve();

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.AreEqual(4, InFlow(a), 1e-6);
            Assert.AreEqual(4, OutFlow(b), 1e-6);
            Assert.IsTrue(recipe.BuiltNode.IsOverproducing(data.Graph.ItemsOn(network.Built!).Single()));
        }

        [TestMethod]
        public void MoveToNetwork_WithoutItem_PullerShort() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder fed = builder.Network(NetworkKind.Train, "Fed");
            GraphBuilder.NetworkBuilder empty = builder.Network(NetworkKind.Train, "Empty");
            GraphBuilder.NetworkMemberBuilder a = fed.Node();
            GraphBuilder.NetworkMemberBuilder b = fed.Node();
            builder.Link(builder.Supply("Plate"), a);
            GraphBuilder.SingletonNodeBuilder consumer = builder.Consumer("Plate").Target(10);
            builder.Link(b, consumer);
            GraphBuilder.BuiltData data = builder.Build();
            data.Solve();

            data.Graph.MoveToNetwork((NetworkNode)b.BuiltNode, empty.Built!);
            data.Solve();

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.IsTrue(consumer.BuiltNode.ManualRateNotMet());
        }

        [TestMethod]
        public void NoNetworks_SolveUnchanged() {
            GraphBuilder builder = GraphBuilder.Create();
            builder.Link(builder.Supply("Ore"), builder.Recipe().Input("Ore", 2).Output("Plate", 1), builder.Consumer("Plate").Target(10));
            GraphBuilder.BuiltData data = builder.Build();
            data.Solve();

            Assert.AreEqual(10, data.ConsumedRate("Plate"), 1e-6);
            Assert.AreEqual(20, data.SupplyRate("Ore"), 1e-6);
        }
    }
}
