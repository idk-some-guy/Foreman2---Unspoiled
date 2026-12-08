using Foreman;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.Serialization;
using Foreman.Core.Tests.Graph;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace Foreman.Core.Tests.Networks {
    [TestClass]
    public class NetworkPullerTests : ForemanTestBase {
        [TestMethod]
        public void Autoconnect_AfterLastFeederDeleted_DoesNotLinkTheUnfedNode() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder train = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = train.Node();
            GraphBuilder.NetworkMemberBuilder b = train.Node();
            GraphBuilder.SingletonNodeBuilder supply = builder.Supply("plate");
            builder.Link(supply, a);
            builder.Link(b, builder.Consumer("plate"));
            GraphBuilder.RecipeBuilder recipe = builder.Recipe().Input("plate", 1).Output("gear", 1);
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.DeleteNode(supply.BuiltNode);

            ProductionGraphSession session = GraphSessionTestHelper.AttachSession(data.Graph);
            int created = GraphAutoconnect.ConnectDisconnectedInputs(session);

            Assert.AreEqual(0, created);
            Assert.IsEmpty(recipe.BuiltNode.InputLinks);
        }

        [TestMethod]
        public void ReplaceQuality_OnSiloPulledFromAnUnfedNode_DropsTheLinkWithoutCrashing() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder train = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = train.Node();
            GraphBuilder.NetworkMemberBuilder b = train.Node();
            GraphBuilder.SingletonNodeBuilder supply = builder.Supply("plate");
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            builder.Link(supply, a);
            builder.Link(b, silo);
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.DeleteNode(supply.BuiltNode);
            Assert.HasCount(1, silo.BuiltNode.InputLinks);

            var better = new QualityPrototype(data.Cache, "uncommon", "Uncommon", "b");
            NodeReplacement replacement = data.Graph.ReplaceRecipeNodeQuality(silo.BuiltNode, better);

            Assert.AreEqual(1, replacement.RemovedLinkCount);
            Assert.IsEmpty(replacement.New.InputLinks);
        }

        [TestMethod]
        public void Load_UnfedPullerLink_Survives() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder train = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = train.Node();
            GraphBuilder.NetworkMemberBuilder b = train.Node();
            GraphBuilder.SingletonNodeBuilder supply = builder.Supply("plate");
            builder.Link(supply, a);
            builder.Link(b, builder.Consumer("plate"));
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.DeleteNode(supply.BuiltNode);
            Assert.HasCount(1, data.Graph.NodeLinks);

            string json = GraphSaveCodec.WriteProductionGraphToString(data.Graph, writeIndented: false);
            var target = new ProductionGraph { DefaultAssemblerQuality = data.Quality };
            ProductionGraph.NewNodeBatch batch = GraphSaveLoader.LoadProductionGraph(target, data.Cache, GraphSaveCodec.ReadProductionGraph(json)!, true, false);

            Assert.HasCount(1, target.NodeLinks);
            Assert.HasCount(1, batch.NewLinks);
            Assert.IsInstanceOfType<NetworkNode>(target.NodeLinks.Single().SupplierNode);
            Assert.IsTrue(target.NodeLinks.Single().IsValid);
        }
    }
}
