using Foreman;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Nodes;
using Foreman.Serialization;
using Foreman.Core.Tests.Graph;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Foreman.Core.Tests.Logistics {
    [TestClass]
    public class LogisticsSerializationTests : ForemanTestBase {
        public TestContext? TestContext { get; set; }

        private static readonly string[] LinkKeys = ["Transport", "Belt", "Pump", "OwnBelt", "Stacked", "FixedLanes", "FixedPumps"];

        private sealed class Rig {
            public required GraphBuilder.BuiltData Data { get; init; }
            public required IBelt Fast { get; init; }
            public required IInserter FastInserter { get; init; }
            public required IPump Pump { get; init; }
            public ProductionGraph Graph => Data.Graph;
            public NodeLink Link => Graph.NodeLinks.First(l => l.ConsumerNode is RecipeNode);
            public RecipeNode Recipe => Graph.Nodes.OfType<RecipeNode>().Single();
            public RecipeNodeController RecipeController => (RecipeNodeController)Recipe.Controller;
        }

        private static Rig BuildRig() {
            GraphBuilder.BuiltData data = GraphSessionTestHelper.BuildSimpleChain();
            data.Solve();
            IBelt fast = TestPrototypeFactory.Belt("fast-belt", 30);
            IInserter fastInserter = TestPrototypeFactory.Inserter("fast-inserter", 0.04);
            IPump pump = TestPrototypeFactory.Pump("pump", 1200);
            TestDataCacheHelper.RegisterBelt(data.Cache, fast);
            TestDataCacheHelper.RegisterInserter(data.Cache, fastInserter);
            TestDataCacheHelper.RegisterPump(data.Cache, pump);
            return new Rig { Data = data, Fast = fast, FastInserter = fastInserter, Pump = pump };
        }

        private static string Write(ProductionGraph graph) => GraphSaveCodec.WriteProductionGraphToString(graph, writeIndented: false);

        private static ProductionGraph Reload(Rig rig, string json, bool applySolverSettings = true) {
            var target = new ProductionGraph { DefaultAssemblerQuality = rig.Data.Quality };
            Load(rig, target, json, applySolverSettings);
            return target;
        }

        private static ProductionGraph.NewNodeBatch Load(Rig rig, ProductionGraph target, string json, bool applySolverSettings) {
            ProductionGraphSaveDocument? document = GraphSaveCodec.ReadProductionGraph(json);
            Assert.IsNotNull(document);
            return GraphSaveLoader.LoadProductionGraph(target, rig.Data.Cache, document, applySolverSettings, applyResearch: false);
        }

        private static NodeLink RecipeLink(ProductionGraph graph) => graph.NodeLinks.First(l => l.ConsumerNode is RecipeNode);

        private static void SetLinkFields(Rig rig) {
            NodeLinkController c = rig.Link.Controller;
            c.SetTransport(TransportKind.Train);
            c.SetBelt(rig.Fast);
            c.SetPump(rig.Pump);
            c.SetOwnBelt(true);
            c.SetStacked(true);
            c.SetFixedLanes(4);
            c.SetFixedPumps(2);
        }

        private static JsonNode EditLinks(string json, Action<JsonObject> edit) {
            JsonNode root = JsonNode.Parse(json)!;
            foreach (JsonNode? link in root["NodeLinks"]!.AsArray())
                edit(link!.AsObject());
            return root;
        }

        [TestMethod]
        public void RoundTrip_LinkFields() {
            Rig rig = BuildRig();
            SetLinkFields(rig);

            NodeLink loaded = RecipeLink(Reload(rig, Write(rig.Graph)));

            Assert.AreEqual(TransportKind.Train, loaded.Transport);
            Assert.AreSame(rig.Fast, loaded.Belt);
            Assert.AreSame(rig.Pump, loaded.Pump);
            Assert.IsTrue(loaded.OwnBelt);
            Assert.IsTrue(loaded.Stacked);
            Assert.AreEqual(4, loaded.FixedLanes);
            Assert.AreEqual(2, loaded.FixedPumps);
        }

        [TestMethod]
        public void RoundTrip_InputFields() {
            Rig rig = BuildRig();
            ItemQualityPair ore = rig.Recipe.ItemInputs.Single();
            rig.RecipeController.SetInputInserter(ore, rig.FastInserter);
            rig.RecipeController.SetInputFixedInserters(ore, 3);

            ProductionGraph target = Reload(rig, Write(rig.Graph));

            RecipeNode loaded = target.Nodes.OfType<RecipeNode>().Single();
            InputLogistics input = loaded.GetInputLogistics(loaded.ItemInputs.Single());
            Assert.AreSame(rig.FastInserter, input.Inserter);
            Assert.AreEqual(3, input.FixedInserters);
        }

        [TestMethod]
        public void RoundTrip_GraphDefaults() {
            Rig rig = BuildRig();
            rig.Graph.DefaultBelt = rig.Fast;
            rig.Graph.DefaultInserter = rig.FastInserter;
            rig.Graph.DefaultPump = rig.Pump;
            rig.Graph.DefaultFluidTransport = TransportKind.Pumped;

            ProductionGraph target = Reload(rig, Write(rig.Graph));

            Assert.AreSame(rig.Fast, target.DefaultBelt);
            Assert.AreSame(rig.FastInserter, target.DefaultInserter);
            Assert.AreSame(rig.Pump, target.DefaultPump);
            Assert.AreEqual(TransportKind.Pumped, target.DefaultFluidTransport);
        }

        [TestMethod]
        public void Load_GraphDefaults_DoNotBumpVersionBeyondTheLoad() {
            Rig rig = BuildRig();
            rig.Graph.DefaultBelt = rig.Fast;
            rig.Graph.DefaultInserter = rig.FastInserter;
            rig.Graph.DefaultPump = rig.Pump;
            rig.Graph.DefaultFluidTransport = TransportKind.Pumped;
            string withDefaults = Write(rig.Graph);
            JsonNode stripped = JsonNode.Parse(withDefaults)!;
            foreach (string key in new[] { "DefaultBelt", "DefaultInserter", "DefaultPump", "DefaultFluidTransport" })
                stripped.AsObject().Remove(key);

            ProductionGraph with = Reload(rig, withDefaults);
            ProductionGraph without = Reload(rig, stripped.ToJsonString());

            Assert.AreSame(rig.Fast, with.DefaultBelt);
            Assert.AreEqual(without.Version, with.Version);
        }

        [TestMethod]
        public void DefaultLink_WritesNoLogisticsKeys() {
            Rig rig = BuildRig();
            JsonNode root = JsonNode.Parse(Write(rig.Graph))!;

            foreach (JsonNode? link in root["NodeLinks"]!.AsArray())
                foreach (string key in LinkKeys)
                    Assert.IsFalse(link!.AsObject().ContainsKey(key), key);
            foreach (JsonNode? node in root["Nodes"]!.AsArray())
                Assert.IsFalse(node!.AsObject().ContainsKey("Inputs"));
            foreach (string key in new[] { "DefaultBelt", "DefaultInserter", "DefaultPump", "DefaultFluidTransport" })
                Assert.IsFalse(root.AsObject().ContainsKey(key), key);
        }

        [TestMethod]
        public async Task OldGraph_LoadsWithDefaults() {
            if (!SpaceAgeDataCacheFixture.PresetsAvailable)
                Assert.Inconclusive($"Space Age preset folder not found: {SpaceAgeDataCacheFixture.PresetsDirectory}");
            Assert.IsNotNull(TestContext);
            GraphViewerSaveDocument? viewer = GraphSaveTestUi.ReadViewer(
                await File.ReadAllTextAsync(FlowchartSample.ResolvePath(), TestContext.CancellationToken).ConfigureAwait(false));
            Assert.IsNotNull(viewer);
            DataCache cache = await SpaceAgeDataCacheFixture.GetLoadedAsync().ConfigureAwait(false);
            var graph = new ProductionGraph();
            GraphSaveTestUi.ApplyViewerUiToGraph(viewer, cache, graph);

            ProductionGraph.NewNodeBatch batch = GraphSaveLoader.LoadProductionGraph(
                graph, cache, viewer.ProductionGraph, applySolverSettings: true, applyResearch: true);

            Assert.IsNotEmpty(batch.NewLinks);
            foreach (NodeLink link in batch.NewLinks) {
                Assert.IsNull(link.Transport);
                Assert.IsNull(link.Belt);
                Assert.IsNull(link.Pump);
                Assert.IsFalse(link.OwnBelt);
                Assert.IsFalse(link.Stacked);
                Assert.IsNull(link.FixedLanes);
                Assert.IsNull(link.FixedPumps);
            }
            foreach (RecipeNode node in batch.NewNodes.OfType<RecipeNode>())
                foreach (ItemQualityPair input in node.ItemInputs)
                    Assert.AreEqual(InputLogistics.Auto, node.GetInputLogistics(input));
        }

        [TestMethod]
        public void Load_UnknownBeltAndInserter_FallBackToDefault() {
            Rig rig = BuildRig();
            ItemQualityPair ore = rig.Recipe.ItemInputs.Single();
            rig.RecipeController.SetInputFixedInserters(ore, 2);
            JsonNode root = EditLinks(Write(rig.Graph), link => {
                link["Transport"] = "Rocket";
                link["Belt"] = "missing-belt";
                link["Pump"] = "missing-pump";
            });
            foreach (JsonNode? node in root["Nodes"]!.AsArray())
                if (node!["Inputs"] is JsonObject inputs)
                    foreach (var entry in inputs)
                        entry.Value!["Inserter"] = "missing-inserter";
            root["DefaultBelt"] = "missing-belt";
            root["DefaultFluidTransport"] = "Rocket";

            IBelt seededBelt = TestPrototypeFactory.Belt("seeded-belt", 7);
            var target = new ProductionGraph { DefaultAssemblerQuality = rig.Data.Quality, DefaultBelt = seededBelt, DefaultFluidTransport = TransportKind.Pumped };
            Load(rig, target, root.ToJsonString(), applySolverSettings: true);

            NodeLink loaded = RecipeLink(target);
            Assert.IsNull(loaded.Transport);
            Assert.IsNull(loaded.Belt);
            Assert.IsNull(loaded.Pump);
            RecipeNode node2 = target.Nodes.OfType<RecipeNode>().Single();
            InputLogistics input = node2.GetInputLogistics(node2.ItemInputs.Single());
            Assert.IsNull(input.Inserter);
            Assert.AreEqual(2, input.FixedInserters);
            Assert.AreSame(seededBelt, target.DefaultBelt);
            Assert.AreEqual(TransportKind.Pumped, target.DefaultFluidTransport);
        }

        [TestMethod]
        public void RoundTrip_FluidDefaultPipeline_ResetsPumpedSeedWhenDefaultsWritten() {
            Rig rig = BuildRig();
            rig.Graph.DefaultBelt = rig.Fast;
            var target = new ProductionGraph { DefaultAssemblerQuality = rig.Data.Quality, DefaultFluidTransport = TransportKind.Pumped };

            Load(rig, target, Write(rig.Graph), applySolverSettings: true);

            Assert.AreSame(rig.Fast, target.DefaultBelt);
            Assert.AreEqual(TransportKind.Pipeline, target.DefaultFluidTransport);
        }

        private static ItemQualityPair AddFuel(Rig rig) {
            var coal = TestDataCacheHelper.GetOrCreateItem(rig.Data.Cache, new SubgroupPrototype(rig.Data.Cache, "§§test:fuel-subgroup", "z"), "coal");
            coal.FuelValue = 4e6;
            rig.RecipeController.SetFuel(coal);
            ItemQualityPair fuel = rig.Recipe.ItemInputs.Single(i => i.Item!.Name == "coal");
            rig.RecipeController.SetInputInserter(fuel, rig.FastInserter);
            rig.RecipeController.SetInputFixedInserters(fuel, 5);
            return fuel;
        }

        private static void AssertFuelInput(RecipeNode node, IInserter inserter) {
            ItemQualityPair fuel = node.ItemInputs.Single(i => i.Item!.Name == "coal");
            InputLogistics input = node.GetInputLogistics(fuel);
            Assert.AreSame(inserter, input.Inserter);
            Assert.AreEqual(5, input.FixedInserters);
        }

        [TestMethod]
        public void RoundTrip_FuelInputFields() {
            Rig rig = BuildRig();
            AddFuel(rig);

            ProductionGraph target = Reload(rig, Write(rig.Graph));

            AssertFuelInput(target.Nodes.OfType<RecipeNode>().Single(), rig.FastInserter);
        }

        [TestMethod]
        public void Paste_CarriesFuelInputFields() {
            Rig rig = BuildRig();
            AddFuel(rig);
            rig.Graph.SerializeNodeIdSet = [rig.Recipe.NodeID];
            string fragment = Write(rig.Graph);
            rig.Graph.SerializeNodeIdSet = null;
            var target = new ProductionGraph { DefaultAssemblerQuality = rig.Data.Quality };

            ProductionGraph.NewNodeBatch batch = Load(rig, target, fragment, applySolverSettings: false);

            AssertFuelInput(batch.NewNodes.OfType<RecipeNode>().Single(), rig.FastInserter);
        }

        [TestMethod]
        public void Paste_CarriesLinkAndInputValues() {
            Rig rig = BuildRig();
            SetLinkFields(rig);
            ItemQualityPair ore = rig.Recipe.ItemInputs.Single();
            rig.RecipeController.SetInputInserter(ore, rig.FastInserter);
            rig.RecipeController.SetInputFixedInserters(ore, 3);
            rig.Graph.DefaultBelt = rig.Fast;
            rig.Graph.DefaultInserter = rig.FastInserter;
            rig.Graph.DefaultPump = rig.Pump;
            rig.Graph.DefaultFluidTransport = TransportKind.Pumped;
            rig.Graph.SerializeNodeIdSet = [rig.Link.SupplierNode.NodeID, rig.Link.ConsumerNode.NodeID];
            string fragment = Write(rig.Graph);
            rig.Graph.SerializeNodeIdSet = null;

            IBelt otherBelt = TestPrototypeFactory.Belt("other-belt", 7);
            var target = new ProductionGraph { DefaultAssemblerQuality = rig.Data.Quality, DefaultBelt = otherBelt };
            ProductionGraph.NewNodeBatch batch = Load(rig, target, fragment, applySolverSettings: false);

            NodeLink pasted = batch.NewLinks.Single();
            Assert.AreEqual(TransportKind.Train, pasted.Transport);
            Assert.AreSame(rig.Fast, pasted.Belt);
            Assert.AreSame(rig.Pump, pasted.Pump);
            Assert.IsTrue(pasted.OwnBelt);
            Assert.IsTrue(pasted.Stacked);
            Assert.AreEqual(4, pasted.FixedLanes);
            Assert.AreEqual(2, pasted.FixedPumps);
            RecipeNode node = batch.NewNodes.OfType<RecipeNode>().Single();
            InputLogistics input = node.GetInputLogistics(node.ItemInputs.Single());
            Assert.AreSame(rig.FastInserter, input.Inserter);
            Assert.AreEqual(3, input.FixedInserters);
            Assert.AreSame(otherBelt, target.DefaultBelt);
            Assert.IsNull(target.DefaultInserter);
            Assert.IsNull(target.DefaultPump);
            Assert.AreEqual(TransportKind.Pipeline, target.DefaultFluidTransport);
        }

        [TestMethod]
        public void Paste_UnknownBelt_FallsBackToDefault() {
            Rig rig = BuildRig();
            rig.Link.Controller.SetBelt(rig.Fast);
            JsonNode root = EditLinks(Write(rig.Graph), link => link["Belt"] = "missing-belt");
            var target = new ProductionGraph { DefaultAssemblerQuality = rig.Data.Quality, DefaultBelt = rig.Fast };

            ProductionGraph.NewNodeBatch batch = Load(rig, target, root.ToJsonString(), applySolverSettings: false);

            NodeLink pasted = batch.NewLinks.Single(l => l.ConsumerNode is RecipeNode);
            Assert.IsNull(pasted.Belt);
            Assert.AreSame(rig.Fast, pasted.EffectiveBelt);
        }
    }
}
