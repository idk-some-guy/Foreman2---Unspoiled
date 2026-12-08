using Foreman;
using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.Serialization;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Foreman.Core.Tests.Networks {
    [TestClass]
    public class NetworkSerializationTests : ForemanTestBase {
        public TestContext? TestContext { get; set; }

        private sealed class Rig {
            public required GraphBuilder.BuiltData Data { get; init; }
            public required GraphBuilder.NetworkBuilder Main { get; init; }
            public required GraphBuilder.NetworkBuilder Air { get; init; }
            public required GraphBuilder.SiloBuilder Silo { get; init; }
            public required IInserter Inserter { get; init; }
            public required IPump Pump { get; init; }
            public ProductionGraph Graph => Data.Graph;
        }

        private static Rig BuildRig() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder main = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkBuilder air = builder.Network(NetworkKind.Bots, "Air");
            GraphBuilder.NetworkMemberBuilder a = main.Node();
            GraphBuilder.NetworkMemberBuilder b = main.Node();
            GraphBuilder.NetworkMemberBuilder c = air.Node();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate", "gear");
            foreach (string name in new[] { "rocket-fuel", "low-density-structure", "processing-unit" })
                builder.Link(builder.Supply(name), silo);
            builder.Link(builder.Supply("plate"), a);
            builder.Link(b, silo);
            builder.Link(builder.Supply("gear"), silo);
            builder.Link(builder.Supply("gear"), c);
            builder.Link(c, builder.Consumer("gear").Target(1));
            GraphBuilder.BuiltData data = builder.Build();

            IInserter inserter = TestPrototypeFactory.Inserter("fast-inserter", 0.04);
            IPump pump = TestPrototypeFactory.Pump("pump", 1200);
            TestDataCacheHelper.RegisterInserter(data.Cache, inserter);
            TestDataCacheHelper.RegisterPump(data.Cache, pump);
            TestDataCacheHelper.RequireStore(data.Cache).RocketSilos[silo.Silo.Name] = silo.Silo;
            return new Rig { Data = data, Main = main, Air = air, Silo = silo, Inserter = inserter, Pump = pump };
        }

        private static void Configure(Rig rig) {
            ProductionGraph graph = rig.Graph;
            graph.SetNetworkFigure(rig.Main.Built!, 120);
            graph.SetNetworkLayout(rig.Main.Built!, 2, 6);
            graph.SetNetworkFixed(rig.Main.Built!, 50);
            graph.SetNetworkFigure(rig.Air.Built!, 500);
            graph.SetNetworkFixed(rig.Air.Built!, 500);

            var first = (NetworkNodeController)graph.Nodes.OfType<NetworkNode>().First().Controller;
            first.SetStationInserter(rig.Inserter);
            first.SetInsertersPerWagon(5);
            first.SetStationPump(rig.Pump);
            first.SetPumpsPerWagon(2);

            var silo = (RocketSiloNodeController)rig.Silo.BuiltNode.Controller;
            silo.SetCargoRate(rig.Silo.Pair("plate"), new CargoRate(RateType.Manual, 10));
            silo.SetLaunchSeconds(45);
        }

        private static string Write(ProductionGraph graph) => GraphSaveCodec.WriteProductionGraphToString(graph, writeIndented: false);

        private static ProductionGraph.NewNodeBatch Load(Rig rig, ProductionGraph target, string json, bool applySolverSettings = true) {
            ProductionGraphSaveDocument? document = GraphSaveCodec.ReadProductionGraph(json);
            Assert.IsNotNull(document);
            target.NetworkFigures = rig.Graph.NetworkFigures;
            return GraphSaveLoader.LoadProductionGraph(target, rig.Data.Cache, document, applySolverSettings, applyResearch: false);
        }

        private static ProductionGraph Reload(Rig rig, string json) {
            var target = new ProductionGraph { DefaultAssemblerQuality = rig.Data.Quality };
            Load(rig, target, json);
            return target;
        }

        private static JsonNode Edit(string json, Action<JsonObject> editNodes) {
            JsonNode root = JsonNode.Parse(json)!;
            foreach (JsonNode? node in root["Nodes"]!.AsArray())
                editNodes(node!.AsObject());
            return root;
        }

        private static string[] LinkSignature(ProductionGraph graph) =>
            [.. graph.NodeLinks.Select(l => $"{l.SupplierNode.GetType().Name}>{l.ConsumerNode.GetType().Name}:{l.Item.Item!.Name}={Math.Round(l.Throughput, 6)}").Order()];

        private static (NetworkKind, string, double?, double?, int?, int?, int, int)[] NetworkSignature(ProductionGraph graph) =>
            [.. graph.Networks.Select(n => (n.Kind, n.Name, n.RoundTripSeconds, n.FlightDistanceTiles, n.FixedTrains, n.FixedRobots, n.Locomotives, n.Wagons))];

        [TestMethod]
        public void RoundTrip_NetworksAndNodes() {
            Rig rig = BuildRig();
            Configure(rig);
            rig.Data.Solve();
            Assert.AreEqual(0, rig.Graph.LastSolveFailures.Count);

            ProductionGraph target = Reload(rig, Write(rig.Graph));
            target.OptimizeGraphNodeValues();

            CollectionAssert.AreEqual(NetworkSignature(rig.Graph), NetworkSignature(target));
            NetworkNode[] before = [.. rig.Graph.Nodes.OfType<NetworkNode>()];
            NetworkNode[] after = [.. target.Nodes.OfType<NetworkNode>()];
            Assert.HasCount(3, after);
            for (int i = 0; i < before.Length; i++) {
                Assert.AreEqual(before[i].Network!.Name, after[i].Network!.Name);
                Assert.AreSame(before[i].StationInserter, after[i].StationInserter);
                Assert.AreEqual(before[i].InsertersPerWagon, after[i].InsertersPerWagon);
                Assert.AreSame(before[i].StationPump, after[i].StationPump);
                Assert.AreEqual(before[i].PumpsPerWagon, after[i].PumpsPerWagon);
            }
            Assert.AreSame(rig.Inserter, after[0].StationInserter);
            Assert.AreSame(after[0].Network, after[1].Network);

            RocketSiloNode silo = target.Nodes.OfType<RocketSiloNode>().Single();
            Assert.AreEqual(2, silo.CargoItems.Count);
            Assert.AreEqual(new CargoRate(RateType.Manual, 10), silo.RateFor(silo.CargoItems.Single(i => i.Item!.Name == "plate")));
            Assert.AreEqual(CargoRate.Auto, silo.RateFor(silo.CargoItems.Single(i => i.Item!.Name == "gear")));
            Assert.AreEqual(45, silo.TypedLaunchSeconds);

            CollectionAssert.AreEqual(LinkSignature(rig.Graph), LinkSignature(target));
            Assert.AreEqual(rig.Silo.BuiltNode.ActualRatePerSec, silo.ActualRatePerSec, 1e-9);
        }

        [TestMethod]
        public void RoundTrip_DefaultsOmitted() {
            GraphBuilder builder = GraphBuilder.Create();
            builder.Network(NetworkKind.Train, "Main").Node();
            GraphBuilder.BuiltData data = builder.Build();

            JsonNode root = JsonNode.Parse(Write(data.Graph))!;

            JsonObject node = root["Nodes"]!.AsArray().Single()!.AsObject();
            foreach (string key in new[] { "StationInserter", "InsertersPerWagon", "StationPump", "PumpsPerWagon", "Cargo", "LaunchSeconds" })
                Assert.IsFalse(node.ContainsKey(key), key);
            Assert.IsTrue(node.ContainsKey("NetworkId"));
            Assert.IsFalse(root["Networks"]!.AsArray().Single()!.AsObject().ContainsKey("FixedTrains"));
        }

        [TestMethod]
        public async Task Load_OldFile_Unchanged() {
            string disk = await File.ReadAllTextAsync(FlowchartSample.ResolvePath(), TestContext!.CancellationToken).ConfigureAwait(false);
            var cache = await SpaceAgeDataCacheFixture.GetLoadedAsync().ConfigureAwait(false);
            GraphViewerSaveDocument? saveDocument = GraphSaveCodec.ReadViewer(disk);
            Assert.IsNotNull(saveDocument);
            Assert.IsEmpty(saveDocument.ProductionGraph.Networks);

            var graph = new ProductionGraph();
            GraphSaveTestUi.ApplyViewerUiToGraph(saveDocument, cache, graph);
            GraphSaveLoader.LoadProductionGraph(graph, cache, saveDocument.ProductionGraph, applySolverSettings: true, applyResearch: true);
            graph.UpdateNodeValues();
            string written = GraphSaveCodec.WriteProductionGraphToString(graph);

            Assert.IsEmpty(graph.Networks);
            Assert.IsFalse(JsonNode.Parse(written)!.AsObject().ContainsKey("Networks"));
            var again = new ProductionGraph();
            GraphSaveTestUi.ApplyViewerUiToGraph(saveDocument, cache, again);
            GraphSaveLoader.LoadProductionGraph(again, cache, GraphSaveCodec.ReadProductionGraph(written)!, applySolverSettings: true, applyResearch: true);
            again.UpdateNodeValues();
            CollectionAssert.AreEqual(
                graph.Nodes.Select(n => Math.Round(n.ActualRatePerSec, 6)).ToArray(),
                again.Nodes.Select(n => Math.Round(n.ActualRatePerSec, 6)).ToArray());
        }

        [TestMethod]
        public void Load_OldRocketPartRecipeNode_StaysRecipe() {
            Rig rig = BuildRig();
            GraphBuilder builder = GraphBuilder.Create();
            builder.Recipe("rocket-part").Input("rocket-fuel", 1).Output("rocket-part", 1);
            GraphBuilder.BuiltData data = builder.Build();
            TestDataCacheHelper.RequireStore(data.Cache).RocketSilos[rig.Silo.Silo.Name] = rig.Silo.Silo;

            string json = Write(data.Graph);
            var target = new ProductionGraph { DefaultAssemblerQuality = data.Quality };
            GraphSaveLoader.LoadProductionGraph(target, data.Cache, GraphSaveCodec.ReadProductionGraph(json)!, true, false);

            Assert.AreEqual(typeof(RecipeNode), target.Nodes.Single().GetType());
        }

        [TestMethod]
        public void Load_SiloWithoutSiloInCache_LoadsAsRecipeNode() {
            Rig rig = BuildRig();
            string json = Write(rig.Graph);
            TestDataCacheHelper.RequireStore(rig.Data.Cache).RocketSilos.Clear();

            ProductionGraph target = Reload(rig, json);

            Assert.IsEmpty(target.Nodes.OfType<RocketSiloNode>());
            Assert.AreEqual(1, target.Nodes.Count(n => n.GetType() == typeof(RecipeNode)));
        }

        [TestMethod]
        public void Load_OutgoingNetworkLinkListedFirst_LoadsAll() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder a = network.Node();
            GraphBuilder.NetworkMemberBuilder b = network.Node();
            builder.Link(builder.Supply("Plate"), a);
            builder.Link(b, builder.Consumer("Plate").Target(1));
            GraphBuilder.BuiltData data = builder.Build();
            JsonNode root = JsonNode.Parse(Write(data.Graph))!;
            JsonArray links = root["NodeLinks"]!.AsArray();
            JsonNode[] reversed = [.. links.Select(l => l!.DeepClone()).Reverse()];
            links.Clear();
            foreach (JsonNode link in reversed)
                links.Add(link);

            var target = new ProductionGraph { DefaultAssemblerQuality = data.Quality };
            ProductionGraph.NewNodeBatch batch = GraphSaveLoader.LoadProductionGraph(target, data.Cache, GraphSaveCodec.ReadProductionGraph(root.ToJsonString())!, true, false);

            Assert.HasCount(2, batch.NewLinks);
            Assert.AreEqual(2, target.NodeLinks.Count());
        }

        [TestMethod]
        public void Load_UnknownNetworkId_NodeIsError() {
            Rig rig = BuildRig();
            string json = Edit(Write(rig.Graph), node => {
                if (node.ContainsKey("NetworkId"))
                    node["NetworkId"] = 999;
            }).ToJsonString();

            ProductionGraph target = Reload(rig, json);

            NetworkNode[] members = [.. target.Nodes.OfType<NetworkNode>()];
            Assert.HasCount(3, members);
            Assert.IsTrue(members.All(m => m.Network is null && m.State == NodeState.Error));
        }

        [TestMethod]
        public void Load_UnknownStationInserter_FallsBackToDefault() {
            Rig rig = BuildRig();
            Configure(rig);
            string json = Edit(Write(rig.Graph), node => {
                if (node.ContainsKey("StationInserter"))
                    node["StationInserter"] = "gone-inserter";
                if (node.ContainsKey("StationPump"))
                    node["StationPump"] = "gone-pump";
            }).ToJsonString();

            ProductionGraph target = Reload(rig, json);

            NetworkNode first = target.Nodes.OfType<NetworkNode>().First();
            Assert.IsNull(first.StationInserter);
            Assert.IsNull(first.StationPump);
            Assert.AreEqual(5, first.InsertersPerWagon);
        }

        [TestMethod]
        public void Paste_SameGraph_ReusesNetwork() {
            Rig rig = BuildRig();
            Configure(rig);
            NetworkNode member = rig.Graph.Nodes.OfType<NetworkNode>().First();
            rig.Graph.SerializeNodeIdSet = [member.NodeID];
            string fragment = Write(rig.Graph);
            rig.Graph.SerializeNodeIdSet = null;
            int networks = rig.Graph.Networks.Count;

            ProductionGraph.NewNodeBatch batch = rig.Graph.InsertNodesFromFragment(rig.Data.Cache, fragment, applySolverSettings: false);

            NetworkNode pasted = batch.NewNodes.OfType<NetworkNode>().Single();
            Assert.AreNotSame(member, pasted);
            Assert.AreSame(member.Network, pasted.Network);
            Assert.AreEqual(networks, rig.Graph.Networks.Count);
            Assert.AreSame(rig.Inserter, pasted.StationInserter);
        }

        [TestMethod]
        public void Paste_NetworkNodeAndSilo_KeepsLinkAndCargoOfAnyQuality() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            GraphBuilder.NetworkBuilder network = builder.Network(NetworkKind.Train, "Main");
            GraphBuilder.NetworkMemberBuilder member = network.Node();
            GraphBuilder.NetworkMemberBuilder feeder = network.Node();
            GraphBuilder.BuiltData data = builder.Build();
            TestDataCacheHelper.RequireStore(data.Cache).RocketSilos[silo.Silo.Name] = silo.Silo;
            var rare = new QualityPrototype(data.Cache, "rare", "Rare", "c") { Level = 2 };
            TestDataCacheHelper.RequireStore(data.Cache).Qualities[data.Quality.Name] = data.Quality;
            TestDataCacheHelper.RequireStore(data.Cache).Qualities[rare.Name] = rare;
            ItemQualityPair rarePlate = new(silo.Pair("plate").Item!, rare);
            NetworkNode a = (NetworkNode)feeder.BuiltNode;
            NetworkNode b = (NetworkNode)member.BuiltNode;
            data.Graph.CreateLink(data.Graph.CreateSupplierNode(rarePlate, Point.Empty), a, rarePlate);
            data.Graph.CreateLink(b, silo.BuiltNode, rarePlate);
            ((RocketSiloNodeController)silo.BuiltNode.Controller).SetCargoRate(rarePlate, new CargoRate(RateType.Manual, 10));
            data.Graph.SerializeNodeIdSet = [b.NodeID, silo.BuiltNode.NodeID];
            string fragment = Write(data.Graph);
            data.Graph.SerializeNodeIdSet = null;

            ProductionGraph.NewNodeBatch batch = data.Graph.InsertNodesFromFragment(data.Cache, fragment, applySolverSettings: false);

            Assert.HasCount(1, batch.NewLinks);
            var pasted = batch.NewNodes.OfType<RocketSiloNode>().Single();
            Assert.AreEqual(rarePlate, pasted.CargoItems.Single());
            Assert.AreEqual(new CargoRate(RateType.Manual, 10), pasted.RateFor(rarePlate));
        }

        [TestMethod]
        public void Load_CargoEntryForUnknownItem_IsSkipped() {
            Rig rig = BuildRig();
            Configure(rig);
            string json = Edit(Write(rig.Graph), node => {
                if (node.ContainsKey("Cargo"))
                    node["Cargo"]!.AsArray()[0]!["Item"] = "no-such-item";
            }).ToJsonString();

            ProductionGraph target = Reload(rig, json);

            Assert.AreEqual(CargoRate.Auto, target.Nodes.OfType<RocketSiloNode>().Single().RateFor(rig.Silo.Pair("plate")));
        }

        [TestMethod]
        public void Paste_OtherGraph_CreatesNetwork() {
            Rig rig = BuildRig();
            Configure(rig);
            NetworkNode member = rig.Graph.Nodes.OfType<NetworkNode>().First();
            rig.Graph.SerializeNodeIdSet = [member.NodeID];
            string fragment = Write(rig.Graph);
            rig.Graph.SerializeNodeIdSet = null;
            var target = new ProductionGraph { DefaultAssemblerQuality = rig.Data.Quality };

            NetworkNode first = Load(rig, target, fragment, applySolverSettings: false).NewNodes.OfType<NetworkNode>().Single();

            Network created = target.Networks.Single();
            Assert.AreSame(created, first.Network);
            Assert.AreEqual((NetworkKind.Train, "Main", 120.0, null, 50, null, 2, 6), (created.Kind, created.Name, created.RoundTripSeconds, created.FlightDistanceTiles, created.FixedTrains, created.FixedRobots, created.Locomotives, created.Wagons));

            NetworkNode second = Load(rig, target, fragment, applySolverSettings: false).NewNodes.OfType<NetworkNode>().Single();
            Assert.AreSame(created, second.Network);
            Assert.HasCount(1, target.Networks);
        }
    }
}
