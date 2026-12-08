using Foreman;
using Foreman.Graph;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.Core.Tests.Graph;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Drawing;
using System.Linq;

namespace Foreman.Core.Tests.Networks {
    [TestClass]
    public class NetworkModelTests : ForemanTestBase {
        private static GraphSessionTestHelper.TestContext Context() => GraphSessionTestHelper.CreateContext();

        [TestMethod]
        public void CreateNetwork_DefaultNames() {
            ProductionGraph graph = Context().NewGraph();

            Network first = graph.CreateNetwork(NetworkKind.Train);
            Network second = graph.CreateNetwork(NetworkKind.Train);
            Assert.AreEqual("Train network 1", first.Name);
            Assert.AreEqual("Train network 2", second.Name);

            graph.DeleteNetwork(first);
            Assert.AreEqual("Train network 1", graph.CreateNetwork(NetworkKind.Train).Name);
            Assert.AreEqual("Bot network 1", graph.CreateNetwork(NetworkKind.Bots).Name);
        }

        [TestMethod]
        public void RenameNetwork_DuplicateOrEmpty_Refused() {
            ProductionGraph graph = Context().NewGraph();
            Network main = graph.CreateNetwork(NetworkKind.Train, "Main");
            Network other = graph.CreateNetwork(NetworkKind.Train);
            Network bots = graph.CreateNetwork(NetworkKind.Bots);

            Assert.IsFalse(graph.RenameNetwork(other, "main"));
            Assert.AreEqual("Train network 1", other.Name);
            Assert.IsTrue(graph.RenameNetwork(bots, "Main"));
            Assert.AreEqual("Main", bots.Name);
            Assert.IsFalse(graph.RenameNetwork(other, "  "));
            Assert.AreEqual("Train network 1", other.Name);
            Assert.IsTrue(graph.RenameNetwork(main, "Main"));
        }

        [TestMethod]
        public void NetworkNode_AcceptsAnyItem_BotsRefuseFluids() {
            GraphSessionTestHelper.TestContext ctx = Context();
            ProductionGraph graph = ctx.NewGraph();
            ItemQualityPair plate = ctx.Item("plate");
            ItemQualityPair water = new(TestDataCacheHelper.GetOrCreateFluid(ctx.Cache, ctx.Subgroup, "water"), ctx.Quality);
            NetworkNode train = graph.CreateNetworkNode(graph.CreateNetwork(NetworkKind.Train), Point.Empty);
            NetworkNode bots = graph.CreateNetworkNode(graph.CreateNetwork(NetworkKind.Bots), Point.Empty);

            Assert.IsTrue(train.CanTakeInput(plate));
            Assert.IsTrue(train.CanTakeInput(water));
            Assert.IsTrue(bots.CanTakeInput(plate));
            Assert.IsFalse(bots.CanTakeInput(water));

            SupplierNode supplier = graph.CreateSupplierNode(plate, Point.Empty);
            NodeLink link = graph.CreateLink(supplier, train, plate);
            Assert.IsTrue(link.IsValid);
        }

        [TestMethod]
        public void NetworkNode_OffersItemsFromAnyMember() {
            GraphSessionTestHelper.TestContext ctx = Context();
            ProductionGraph graph = ctx.NewGraph();
            ItemQualityPair plate = ctx.Item("plate");
            ItemQualityPair gear = ctx.Item("gear");
            Network network = graph.CreateNetwork(NetworkKind.Train);
            NetworkNode a = graph.CreateNetworkNode(network, Point.Empty);
            NetworkNode b = graph.CreateNetworkNode(network, Point.Empty);
            graph.CreateLink(graph.CreateSupplierNode(plate, Point.Empty), a, plate);

            Assert.IsTrue(b.CanGiveOutput(plate));
            Assert.IsFalse(b.CanGiveOutput(gear));
            Assert.IsEmpty(b.Outputs);

            ConsumerNode consumer = graph.CreateConsumerNode(plate, Point.Empty);
            NodeLink pulled = graph.CreateLink(b, consumer, plate);
            Assert.IsTrue(pulled.IsValid);
            CollectionAssert.AreEqual(new[] { plate }, b.Outputs.ToArray());
        }

        [TestMethod]
        public void NetworkNode_TabsFollowLinks() {
            GraphSessionTestHelper.TestContext ctx = Context();
            ProductionGraph graph = ctx.NewGraph();
            ItemQualityPair plate = ctx.Item("plate");
            ItemQualityPair gear = ctx.Item("gear");
            NetworkNode node = graph.CreateNetworkNode(graph.CreateNetwork(NetworkKind.Train), Point.Empty);
            NodeLink first = graph.CreateLink(graph.CreateSupplierNode(plate, Point.Empty), node, plate);
            graph.CreateLink(graph.CreateSupplierNode(gear, Point.Empty), node, gear);

            CollectionAssert.AreEqual(new[] { plate, gear }, node.Inputs.ToArray());
            graph.DeleteLink(first);
            CollectionAssert.AreEqual(new[] { gear }, node.Inputs.ToArray());
        }

        [TestMethod]
        public void NetworkLinks_TakeTheNetworkKind() {
            GraphSessionTestHelper.TestContext ctx = Context();
            ProductionGraph graph = ctx.NewGraph();
            ItemQualityPair plate = ctx.Item("plate");
            NetworkNode train = graph.CreateNetworkNode(graph.CreateNetwork(NetworkKind.Train), Point.Empty);
            NetworkNode bots = graph.CreateNetworkNode(graph.CreateNetwork(NetworkKind.Bots), Point.Empty);
            NodeLink intoTrain = graph.CreateLink(graph.CreateSupplierNode(plate, Point.Empty), train, plate);
            NodeLink intoBots = graph.CreateLink(graph.CreateSupplierNode(plate, Point.Empty), bots, plate);
            NodeLink plain = graph.CreateLink(graph.CreateSupplierNode(plate, Point.Empty), graph.CreateConsumerNode(plate, Point.Empty), plate);

            Assert.AreEqual(TransportKind.Train, intoTrain.EffectiveTransport);
            Assert.AreEqual(TransportKind.Bots, intoBots.EffectiveTransport);
            Assert.AreSame(train, intoTrain.NetworkEnd);
            Assert.IsNull(plain.NetworkEnd);
            Assert.AreEqual(TransportKind.Belt, plain.EffectiveTransport);
        }

        [TestMethod]
        public void GraphBuilder_LinksIntoAndOutOfNetworkMembers() {
            var builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = network.Node();
            GraphBuilder.NetworkMemberBuilder b = network.Node();
            builder.Link(builder.Supply("plate"), a);
            builder.Link(b, builder.Consumer("plate"));

            GraphBuilder.BuiltData data = builder.Build();

            Assert.AreEqual("Main", network.Built!.Name);
            Assert.HasCount(1, ((NetworkNode)a.BuiltNode).InputLinks);
            Assert.HasCount(1, ((NetworkNode)b.BuiltNode).OutputLinks);
            Assert.HasCount(2, data.Graph.NodeLinks);
        }

        [TestMethod]
        public void Components_JoinNetworkMembers() {
            ProductionGraph graph = Context().NewGraph();
            Network one = graph.CreateNetwork(NetworkKind.Train);
            Network two = graph.CreateNetwork(NetworkKind.Train);
            graph.CreateNetworkNode(one, Point.Empty);
            graph.CreateNetworkNode(one, Point.Empty);
            graph.CreateNetworkNode(two, Point.Empty);

            var groups = graph.GetConnectedNodeGroups(true).Select(g => g.Count()).OrderBy(c => c).ToArray();

            CollectionAssert.AreEqual(new[] { 1, 2 }, groups);
        }

        [TestMethod]
        public void DeleteNetwork_DeletesItsNodes() {
            GraphSessionTestHelper.TestContext ctx = Context();
            ProductionGraph graph = ctx.NewGraph();
            ItemQualityPair plate = ctx.Item("plate");
            ItemQualityPair gear = ctx.Item("gear");
            Network network = graph.CreateNetwork(NetworkKind.Train);
            NetworkNode a = graph.CreateNetworkNode(network, Point.Empty);
            NetworkNode b = graph.CreateNetworkNode(network, Point.Empty);
            graph.CreateLink(graph.CreateSupplierNode(plate, Point.Empty), a, plate);
            graph.CreateLink(graph.CreateSupplierNode(gear, Point.Empty), a, gear);
            graph.CreateLink(graph.CreateSupplierNode(plate, Point.Empty), b, plate);
            Assert.AreEqual(3, graph.NodeLinks.Count());

            graph.DeleteNetwork(network);

            Assert.IsEmpty(graph.Networks);
            Assert.IsFalse(graph.Nodes.OfType<NetworkNode>().Any());
            Assert.IsEmpty(graph.NodeLinks);

            Network kept = graph.CreateNetwork(NetworkKind.Train);
            NetworkNode only = graph.CreateNetworkNode(kept, Point.Empty);
            graph.DeleteNode(only);
            Assert.HasCount(1, graph.Networks);
        }

        [TestMethod]
        public void MoveToNetwork_KeepsLinks() {
            GraphSessionTestHelper.TestContext ctx = Context();
            ProductionGraph graph = ctx.NewGraph();
            ItemQualityPair plate = ctx.Item("plate");
            Network from = graph.CreateNetwork(NetworkKind.Train);
            Network to = graph.CreateNetwork(NetworkKind.Train);
            Network bots = graph.CreateNetwork(NetworkKind.Bots);
            NetworkNode node = graph.CreateNetworkNode(from, Point.Empty);
            graph.CreateLink(graph.CreateSupplierNode(plate, Point.Empty), node, plate);

            graph.MoveToNetwork(node, to);

            Assert.AreSame(to, node.Network);
            Assert.HasCount(1, node.InputLinks);
            Assert.Throws<ArgumentException>(() => graph.MoveToNetwork(node, bots));
            Assert.AreSame(to, node.Network);
        }

        [TestMethod]
        public void MoveToNetwork_RefreshesStateAndDirtiesTheSolve() {
            ProductionGraph graph = Context().NewGraph();
            NetworkNode node = graph.CreateNetworkNode(graph.CreateNetwork(NetworkKind.Train), Point.Empty);
            Network target = graph.CreateNetwork(NetworkKind.Train);
            node.Network = null;
            node.UpdateState();
            Assert.AreEqual(NodeState.Error, node.State);
            graph.UpdateNodeValues();
            Assert.IsTrue(node.IsClean);
            graph.PauseUpdates = true;

            graph.MoveToNetwork(node, target);

            Assert.AreNotEqual(NodeState.Error, node.State);
            Assert.IsFalse(node.IsClean);
            Assert.IsNotEmpty(graph.GetConnectedNodeGroups(false));
        }

        [TestMethod]
        public void CreateNetwork_ExplicitDuplicateNames_GetASuffix() {
            ProductionGraph graph = Context().NewGraph();

            graph.CreateNetwork(NetworkKind.Train, "Main");
            Assert.AreEqual("main 2", graph.CreateNetwork(NetworkKind.Train, "main").Name);
            Assert.AreEqual("Main 3", graph.CreateNetwork(NetworkKind.Train, " Main ").Name);
            Assert.AreEqual("Main", graph.CreateNetwork(NetworkKind.Bots, "Main").Name);

            Network first = graph.CreateNetwork(NetworkKind.Train);
            Assert.IsTrue(graph.RenameNetwork(first, "train network 1"));
            Assert.AreEqual("Train network 2", graph.CreateNetwork(NetworkKind.Train).Name);
        }

        [TestMethod]
        public void NetworkNodes_NeverLinkToEachOther() {
            GraphSessionTestHelper.TestContext ctx = Context();
            ProductionGraph graph = ctx.NewGraph();
            ItemQualityPair plate = ctx.Item("plate");
            Network train = graph.CreateNetwork(NetworkKind.Train);
            NetworkNode a = graph.CreateNetworkNode(train, Point.Empty);
            NetworkNode b = graph.CreateNetworkNode(train, Point.Empty);
            NetworkNode otherTrain = graph.CreateNetworkNode(graph.CreateNetwork(NetworkKind.Train), Point.Empty);
            NetworkNode bots = graph.CreateNetworkNode(graph.CreateNetwork(NetworkKind.Bots), Point.Empty);
            graph.CreateLink(graph.CreateSupplierNode(plate, Point.Empty), a, plate);

            foreach (NetworkNode consumer in new[] { b, otherTrain, bots }) {
                Assert.IsFalse(LinkChecker.IsPossibleConnection(plate, a, consumer));
                Assert.Throws<ArgumentException>(() => graph.CreateLink(a, consumer, plate));
            }
            Assert.IsFalse(LinkChecker.IsPossibleConnection(plate, bots, a));
            Assert.HasCount(1, graph.NodeLinks);
        }

        [TestMethod]
        public void NetworkNode_WithoutNetwork_IsError() {
            ProductionGraph graph = Context().NewGraph();
            NetworkNode node = graph.CreateNetworkNode(graph.CreateNetwork(NetworkKind.Train), Point.Empty);

            node.Network = null;
            node.UpdateState();

            Assert.AreEqual(NodeState.Error, node.State);
        }

        [TestMethod]
        public void Setters_ClampAndRaise() {
            ProductionGraph graph = Context().NewGraph();
            Network train = graph.CreateNetwork(NetworkKind.Train);
            Network bots = graph.CreateNetwork(NetworkKind.Bots);
            int raised = 0;
            graph.NetworksChanged += (_, _) => raised++;

            graph.SetNetworkFigure(train, 99999);
            graph.SetNetworkFigure(bots, 0);
            graph.SetNetworkLayout(train, 0, 99);
            graph.SetNetworkFixed(train, 0);
            graph.SetNetworkFixed(bots, 1000000);

            Assert.AreEqual(3600, train.RoundTripSeconds);
            Assert.AreEqual(3600, train.Figure);
            Assert.AreEqual(1, bots.FlightDistanceTiles);
            Assert.AreEqual(1, train.Locomotives);
            Assert.AreEqual(50, train.Wagons);
            Assert.AreEqual(1, train.FixedTrains);
            Assert.AreEqual(99999, bots.FixedRobots);
            Assert.AreEqual(99999, bots.FixedCount);
            Assert.AreEqual(5, raised);
        }

        [TestMethod]
        public void NetworksChanged_RaisedForLinksOnNetworkNodes() {
            GraphSessionTestHelper.TestContext ctx = Context();
            ProductionGraph graph = ctx.NewGraph();
            ItemQualityPair plate = ctx.Item("plate");
            NetworkNode node = graph.CreateNetworkNode(graph.CreateNetwork(NetworkKind.Train), Point.Empty);
            SupplierNode supplier = graph.CreateSupplierNode(plate, Point.Empty);
            int raised = 0;
            graph.NetworksChanged += (_, _) => raised++;

            NodeLink link = graph.CreateLink(supplier, node, plate);
            graph.DeleteLink(link);
            graph.CreateLink(supplier, graph.CreateConsumerNode(plate, Point.Empty), plate);

            Assert.AreEqual(2, raised);
        }

        [TestMethod]
        public void NetworkNodeController_ClampsAndFallsBack() {
            GraphSessionTestHelper.TestContext ctx = Context();
            ProductionGraph graph = ctx.NewGraph();
            NetworkNode node = graph.CreateNetworkNode(graph.CreateNetwork(NetworkKind.Train), Point.Empty);
            var controller = (NetworkNodeController)node.Controller;

            controller.SetInsertersPerWagon(99);
            controller.SetPumpsPerWagon(0);

            Assert.AreEqual(12, node.InsertersPerWagon);
            Assert.AreEqual(1, node.PumpsPerWagon);
            Assert.IsNull(node.EffectiveStationInserter);
        }

        [TestMethod]
        public void Editor_CreatesAndRaisesNetworksChanged() {
            ProductionGraph graph = Context().NewGraph();
            ProductionGraphSession session = GraphSessionTestHelper.AttachSession(graph);
            int raised = 0;
            session.NetworksChanged += (_, _) => raised++;

            Network network = session.Editor.CreateNetwork(NetworkKind.Train);
            Assert.AreEqual(1, raised);
            NodeId id = session.Editor.CreateNetworkNode(network.Id, Point.Empty);

            Assert.IsGreaterThanOrEqualTo(2, raised);
            Assert.IsTrue(session.View.TryGetNode(id, out INodeViewModel? viewModel));
            var networkViewModel = (INetworkNodeViewModel)viewModel!;
            Assert.AreSame(network, networkViewModel.Network);
            Assert.AreEqual(NodeType.Network, networkViewModel.NodeType);

            Assert.IsTrue(session.Editor.RenameNetwork(network.Id, "Main"));
            session.Editor.SetNetworkFixed(network.Id, 3);
            session.Editor.DeleteNetwork(network.Id);
            Assert.IsEmpty(graph.Networks);
        }
    }
}
