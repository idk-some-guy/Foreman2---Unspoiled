using Foreman;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Nodes;
using Foreman.Core.Tests.Graph;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Foreman.Core.Tests.Logistics {
    [TestClass]
    public class LogisticsModelTests : ForemanTestBase {
        private sealed class Rig {
            public required ProductionGraph Graph { get; init; }
            public required NodeLink Link { get; init; }
            public required RecipeNode Recipe { get; init; }
            public required DataCache Cache { get; init; }
            public required ManualTaskScheduler Worker { get; init; }
            public required ManualSyncContext Context { get; init; }
            public required List<string> Events { get; init; }
            public int Updated { get; set; }

            public int Solves => Events.Count(e => e == "started");

            public void Drain() {
                Worker.RunAll();
                Context.RunAll();
            }
        }

        private static Rig BuildItemRig() {
            GraphBuilder.BuiltData data = GraphSessionTestHelper.BuildSimpleChain();
            data.Solve();
            return Wire(data.Graph, data.Cache, data.Graph.NodeLinks.First(l => l.ConsumerNode is RecipeNode));
        }

        private static Rig BuildFluidRig() {
            GraphSessionTestHelper.TestContext ctx = GraphSessionTestHelper.CreateContext();
            ProductionGraph graph = ctx.NewGraph();
            FluidPrototype steam = TestDataCacheHelper.GetOrCreateFluid(ctx.Cache, ctx.Subgroup, "steam");
            ItemPrototype ore = TestDataCacheHelper.GetOrCreateItem(ctx.Cache, ctx.Subgroup, "ore");
            ItemPrototype plate = TestDataCacheHelper.GetOrCreateItem(ctx.Cache, ctx.Subgroup, "plate");
            var recipe = new RecipePrototype(ctx.Cache, "fluid-recipe", "fluid-recipe", ctx.Subgroup, "z");
            TestPrototypeFactory.SetRecipeTime(recipe, 1);
            TestPrototypeFactory.LinkRecipeAndAssembler(recipe, (AssemblerPrototype)TestPrototypeFactory.CreateTestAssembler(ctx.Cache));
            TestDataCacheHelper.RegisterRecipe(ctx.Cache, recipe);
            recipe.InternalOneWayAddIngredient(steam, 10);
            recipe.InternalOneWayAddIngredient(ore, 1);
            recipe.InternalOneWayAddProduct(plate, 1, 0);
            RecipeNode node = graph.CreateRecipeNode(new RecipeQualityPair(recipe, ctx.Quality), Point.Empty);
            var steamPair = new ItemQualityPair(steam, ctx.Quality);
            BaseNode supplier = graph.CreateSupplierNode(steamPair, Point.Empty);
            NodeLink link = graph.CreateLink(supplier, node, steamPair, LinkRouting.Rounded);
            return Wire(graph, ctx.Cache, link);
        }

        private static Rig Wire(ProductionGraph graph, DataCache cache, NodeLink link) {
            (ManualTaskScheduler worker, ManualSyncContext context, List<string> events) = SolveWiring.Wire(graph);
            var rig = new Rig { Graph = graph, Link = link, Recipe = graph.Nodes.OfType<RecipeNode>().Single(), Cache = cache, Worker = worker, Context = context, Events = events };
            graph.LogisticsUpdated += (_, _) => rig.Updated++;
            return rig;
        }

        private static ItemQualityPair OreOf(Rig rig) => rig.Recipe.ItemInputs.Single();

        [TestMethod]
        public void NewLink_IsAutoAndGraphDefault() {
            Rig item = BuildItemRig();
            IBelt belt = TestPrototypeFactory.Belt("b", 15);
            item.Graph.DefaultBelt = belt;
            Rig fluid = BuildFluidRig();

            Assert.IsNull(item.Link.Transport);
            Assert.AreEqual(TransportKind.Belt, item.Link.EffectiveTransport);
            Assert.AreSame(belt, item.Link.EffectiveBelt);
            Assert.IsNull(fluid.Link.Transport);
            Assert.AreEqual(TransportKind.Pipeline, fluid.Link.EffectiveTransport);
        }

        [TestMethod]
        public void SetTransport_FluidOnItemLink_Throws() {
            Rig item = BuildItemRig();
            Rig fluid = BuildFluidRig();

            Assert.ThrowsExactly<ArgumentException>(() => item.Link.Controller.SetTransport(TransportKind.Pumped));
            Assert.ThrowsExactly<ArgumentException>(() => fluid.Link.Controller.SetTransport(TransportKind.Belt));
            item.Link.Controller.SetTransport(TransportKind.Train);
            Assert.AreEqual(TransportKind.Train, item.Link.EffectiveTransport);
        }

        [TestMethod]
        public void FluidDefault_Pumped_AppliesToAutoFluidLinks() {
            Rig fluid = BuildFluidRig();

            fluid.Graph.DefaultFluidTransport = TransportKind.Pumped;

            Assert.AreEqual(TransportKind.Pumped, fluid.Link.EffectiveTransport);
            fluid.Link.Controller.SetTransport(TransportKind.Pipeline);
            Assert.AreEqual(TransportKind.Pipeline, fluid.Link.EffectiveTransport);
            Assert.ThrowsExactly<ArgumentException>(() => fluid.Graph.DefaultFluidTransport = TransportKind.Belt);
        }

        [TestMethod]
        public void SetBelt_AutoLink_RecomputesWithoutSolve() {
            Rig rig = BuildItemRig();
            long version = rig.Graph.Version;

            rig.Link.Controller.SetBelt(TestPrototypeFactory.Belt("fast", 30));
            rig.Drain();

            Assert.AreEqual(1, rig.Updated);
            Assert.AreEqual(0, rig.Solves);
            Assert.AreEqual(version + 1, rig.Graph.Version);
        }

        [TestMethod]
        public void SetBelt_SameValue_IsNoOp() {
            Rig rig = BuildItemRig();
            long version = rig.Graph.Version;

            rig.Link.Controller.SetBelt(null);
            rig.Link.Controller.SetStacked(false);
            rig.Link.Controller.SetOwnBelt(false);

            Assert.AreEqual(0, rig.Updated);
            Assert.AreEqual(version, rig.Graph.Version);
        }

        [TestMethod]
        public void SetFixedLanes_RequestsOneSolve() {
            Rig rig = BuildItemRig();

            rig.Link.Controller.SetFixedLanes(0);
            rig.Drain();
            Assert.AreEqual(1, rig.Link.FixedLanes);
            Assert.AreEqual(1, rig.Solves);

            rig.Link.Controller.SetFixedLanes(1000);
            rig.Drain();
            Assert.AreEqual(999, rig.Link.FixedLanes);
            Assert.AreEqual(2, rig.Solves);
            Assert.AreEqual(rig.Solves, rig.Updated);
        }

        [TestMethod]
        public void SetFixedLanes_Cleared_RequestsSolve() {
            Rig rig = BuildItemRig();
            rig.Link.Controller.SetFixedLanes(3);
            rig.Drain();

            rig.Link.Controller.SetFixedLanes(null);
            rig.Drain();

            Assert.IsNull(rig.Link.FixedLanes);
            Assert.AreEqual(2, rig.Solves);
        }

        [TestMethod]
        public void SetBelt_OnFixedLink_RequestsOneSolve() {
            Rig rig = BuildItemRig();
            rig.Link.Controller.SetFixedLanes(2);
            rig.Drain();
            int solves = rig.Solves;

            rig.Link.Controller.SetBelt(TestPrototypeFactory.Belt("fast", 30));
            rig.Drain();

            Assert.AreEqual(solves + 1, rig.Solves);
            Assert.AreEqual(rig.Solves, rig.Updated);
        }

        [TestMethod]
        public void SetFixedPumps_ClampsTo99() {
            Rig rig = BuildFluidRig();
            rig.Link.Controller.SetTransport(TransportKind.Pumped);

            rig.Link.Controller.SetFixedPumps(100);
            Assert.AreEqual(99, rig.Link.FixedPumps);
            rig.Link.Controller.SetFixedPumps(0);
            Assert.AreEqual(1, rig.Link.FixedPumps);
            rig.Drain();
            Assert.AreEqual(2, rig.Solves);
        }

        [TestMethod]
        public void InputInserter_DefaultsAndOverride() {
            Rig rig = BuildItemRig();
            IInserter basic = TestPrototypeFactory.Inserter("inserter", 0.014);
            IInserter fast = TestPrototypeFactory.Inserter("fast-inserter", 0.04);
            rig.Graph.DefaultInserter = basic;
            ItemQualityPair ore = OreOf(rig);

            Assert.AreSame(basic, rig.Recipe.EffectiveInserter(ore));
            Assert.AreEqual(InputLogistics.Auto, rig.Recipe.GetInputLogistics(ore));

            ((RecipeNodeController)rig.Recipe.Controller).SetInputInserter(ore, fast);
            Assert.AreSame(fast, rig.Recipe.EffectiveInserter(ore));

            ((RecipeNodeController)rig.Recipe.Controller).SetInputInserter(ore, null);
            Assert.AreSame(basic, rig.Recipe.EffectiveInserter(ore));
        }

        [TestMethod]
        public void SetInputFixedInserters_FluidInput_Throws() {
            Rig rig = BuildFluidRig();
            ItemQualityPair steam = rig.Recipe.Inputs.Single(i => i.Item is IFluid);
            var controller = (RecipeNodeController)rig.Recipe.Controller;

            Assert.ThrowsExactly<ArgumentException>(() => controller.SetInputFixedInserters(steam, 2));
            Assert.ThrowsExactly<ArgumentException>(() => controller.SetInputInserter(steam, null));
            Assert.AreEqual(1, rig.Recipe.ItemInputs.Count());
        }

        [TestMethod]
        public void SetInputFixedInserters_RequestsOneSolve() {
            Rig rig = BuildItemRig();
            ItemQualityPair ore = OreOf(rig);
            var controller = (RecipeNodeController)rig.Recipe.Controller;

            controller.SetInputFixedInserters(ore, 500);
            rig.Drain();

            Assert.AreEqual(99, rig.Recipe.GetInputLogistics(ore).FixedInserters);
            Assert.AreEqual(1, rig.Solves);
            Assert.AreEqual(rig.Solves, rig.Updated);
        }

        [TestMethod]
        public void SetInputInserter_NoFixedCount_RecomputesWithoutSolve() {
            Rig rig = BuildItemRig();

            ((RecipeNodeController)rig.Recipe.Controller).SetInputInserter(OreOf(rig), TestPrototypeFactory.Inserter("fast-inserter", 0.04));
            rig.Drain();

            Assert.AreEqual(1, rig.Updated);
            Assert.AreEqual(0, rig.Solves);
        }

        [TestMethod]
        public void DefaultBelt_Change_NoFixedUser_DoesNotSolve() {
            Rig rig = BuildItemRig();
            rig.Link.Controller.SetBelt(TestPrototypeFactory.Belt("own", 30));
            rig.Link.Controller.SetFixedLanes(2);
            rig.Drain();
            int solves = rig.Solves;
            rig.Updated = 0;

            rig.Graph.DefaultBelt = TestPrototypeFactory.Belt("b", 15);
            rig.Drain();

            Assert.AreEqual(solves, rig.Solves);
            Assert.AreEqual(1, rig.Updated);
        }

        [TestMethod]
        public void DefaultBelt_Change_WithFixedUser_Solves() {
            Rig rig = BuildItemRig();
            rig.Link.Controller.SetFixedLanes(2);
            rig.Drain();
            int solves = rig.Solves;

            rig.Graph.DefaultBelt = TestPrototypeFactory.Belt("b", 15);
            rig.Drain();

            Assert.AreEqual(solves + 1, rig.Solves);
        }

        [TestMethod]
        public void DefaultInserter_Change_WithFixedUser_Solves() {
            Rig rig = BuildItemRig();
            ((RecipeNodeController)rig.Recipe.Controller).SetInputFixedInserters(OreOf(rig), 2);
            rig.Drain();
            int solves = rig.Solves;

            rig.Graph.DefaultInserter = TestPrototypeFactory.Inserter("inserter", 0.014);
            rig.Drain();

            Assert.AreEqual(solves + 1, rig.Solves);
        }

        [TestMethod]
        public void SeedDefaults_StoredNameMissing_UsesSlowest() {
            var cache = new DataCache(false);
            TestDataCacheHelper.RegisterBelt(cache, TestPrototypeFactory.Belt("fast-transport-belt", 30));
            TestDataCacheHelper.RegisterBelt(cache, TestPrototypeFactory.Belt("transport-belt", 15));
            TestDataCacheHelper.RegisterBelt(cache, TestPrototypeFactory.Belt("express-transport-belt", 45));
            TestDataCacheHelper.RegisterInserter(cache, TestPrototypeFactory.Inserter("fast-inserter", 0.04));
            TestDataCacheHelper.RegisterInserter(cache, TestPrototypeFactory.Inserter("inserter", 0.014));
            TestDataCacheHelper.RegisterPump(cache, TestPrototypeFactory.Pump("pump", 1200));
            var graph = new ProductionGraph();
            long version = graph.Version;

            graph.SeedLogisticsDefaults(cache, "turbo-transport-belt", "fast-inserter", "no-such-pump", TransportKind.Pumped);

            Assert.AreEqual("transport-belt", graph.DefaultBelt!.Name);
            Assert.AreEqual("fast-inserter", graph.DefaultInserter!.Name);
            Assert.AreEqual("pump", graph.DefaultPump!.Name);
            Assert.AreEqual(TransportKind.Pumped, graph.DefaultFluidTransport);
            Assert.AreEqual(version, graph.Version);

            graph.SeedLogisticsDefaults(cache, "express-transport-belt", null, null, TransportKind.Pipeline);
            Assert.AreEqual("express-transport-belt", graph.DefaultBelt!.Name);
            Assert.AreEqual("inserter", graph.DefaultInserter!.Name);
        }

        [TestMethod]
        public void SeedDefaults_NoEntities_IsNull() {
            var graph = new ProductionGraph();

            graph.SeedLogisticsDefaults(new DataCache(false), "transport-belt", "inserter", "pump", TransportKind.Pipeline);

            Assert.IsNull(graph.DefaultBelt);
            Assert.IsNull(graph.DefaultInserter);
            Assert.IsNull(graph.DefaultPump);
        }

        [TestMethod]
        public void SeedDefaults_FluidTransportRejectsItemKinds() {
            var graph = new ProductionGraph();
            var cache = new DataCache(false);

            foreach (TransportKind kind in new[] { TransportKind.Belt, TransportKind.Train, TransportKind.Bots })
                Assert.ThrowsExactly<ArgumentException>(() => graph.SeedLogisticsDefaults(cache, null, null, null, kind));
        }

        [TestMethod]
        public void BySpeed_OrdersSlowestFirstThenByName() {
            IBelt[] belts = [TestPrototypeFactory.Belt("b", 30), TestPrototypeFactory.Belt("z", 15), TestPrototypeFactory.Belt("a", 15)];
            IInserter[] inserters = [TestPrototypeFactory.Inserter("fast", 0.04), TestPrototypeFactory.Inserter("slow", 0.014), TestPrototypeFactory.Inserter("alpha", 0.014)];
            IPump[] pumps = [TestPrototypeFactory.Pump("big", 2400), TestPrototypeFactory.Pump("small", 1200)];

            CollectionAssert.AreEqual(new[] { "a", "z", "b" }, LogisticsMath.BySpeed(belts).Select(b => b.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "alpha", "slow", "fast" }, LogisticsMath.BySpeed(inserters).Select(i => i.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "small", "big" }, LogisticsMath.BySpeed(pumps).Select(p => p.Name).ToArray());
            Assert.AreEqual("a", LogisticsMath.Slowest(belts)!.Name);
            Assert.IsNull(LogisticsMath.Slowest(Array.Empty<IPump>()));
        }

        [TestMethod]
        public void AllowedFor_SplitsItemsAndFluids() {
            Rig item = BuildItemRig();
            Rig fluid = BuildFluidRig();

            CollectionAssert.AreEqual(new[] { TransportKind.Belt, TransportKind.Train, TransportKind.Bots }, TransportKinds.AllowedFor(item.Link.Item).ToArray());
            CollectionAssert.AreEqual(new[] { TransportKind.Pipeline, TransportKind.Pumped }, TransportKinds.AllowedFor(fluid.Link.Item).ToArray());
        }

        [TestMethod]
        public void ClearGraph_RestoresSeededDefaults() {
            var cache = new DataCache(false);
            TestDataCacheHelper.RegisterBelt(cache, TestPrototypeFactory.Belt("transport-belt", 15));
            TestDataCacheHelper.RegisterBelt(cache, TestPrototypeFactory.Belt("fast-transport-belt", 30));
            var graph = new ProductionGraph();
            graph.SeedLogisticsDefaults(cache, "transport-belt", null, null, TransportKind.Pipeline);

            graph.DefaultBelt = cache.Belts["fast-transport-belt"];
            graph.DefaultFluidTransport = TransportKind.Pumped;
            graph.ClearGraph();

            Assert.AreEqual("transport-belt", graph.DefaultBelt!.Name);
            Assert.AreEqual(TransportKind.Pipeline, graph.DefaultFluidTransport);
        }

        [TestMethod]
        public void StaleFixedPumps_OnBeltLink_DoesNotForceSolves() {
            Rig rig = BuildItemRig();
            rig.Link.Controller.SetFixedPumps(3);
            rig.Link.Controller.SetBelt(TestPrototypeFactory.Belt("fast", 30));
            rig.Drain();

            Assert.AreEqual(0, rig.Solves);
            Assert.AreEqual(2, rig.Updated);
        }

        [TestMethod]
        public void DefaultPump_Change_WithFixedPumpedUser_Solves() {
            Rig rig = BuildFluidRig();
            rig.Link.Controller.SetTransport(TransportKind.Pumped);
            rig.Link.Controller.SetFixedPumps(2);
            rig.Drain();
            int solves = rig.Solves;

            rig.Graph.DefaultPump = TestPrototypeFactory.Pump("pump", 1200);
            rig.Drain();

            Assert.AreEqual(solves + 1, rig.Solves);
        }

        [TestMethod]
        public void Editor_SetLogisticsDefaults_WithoutCache_KeepsDefaults() {
            var graph = new ProductionGraph();
            IBelt belt = TestPrototypeFactory.Belt("b", 15);
            graph.DefaultBelt = belt;
            var session = GraphSessionTestHelper.AttachSession(graph);

            session.Editor.SetLogisticsDefaults("b", "inserter", "pump", TransportKind.Pumped);

            Assert.AreSame(belt, graph.DefaultBelt);
            Assert.AreEqual(TransportKind.Pipeline, graph.DefaultFluidTransport);
        }

        [TestMethod]
        public void BySpeed_OutOfRangeRotationSpeed_RanksFinite() {
            IInserter[] inserters = [TestPrototypeFactory.Inserter("huge", 2), TestPrototypeFactory.Inserter("dead", 0), TestPrototypeFactory.Inserter("normal", 0.04)];

            CollectionAssert.AreEqual(new[] { "dead", "normal", "huge" }, LogisticsMath.BySpeed(inserters).Select(i => i.Name).ToArray());
        }

        [TestMethod]
        public void AllowedFor_ReturnsReadOnlyLists() {
            Rig item = BuildItemRig();

            Assert.IsNull(TransportKinds.AllowedFor(item.Link.Item) as TransportKind[]);
            Assert.ThrowsExactly<NotSupportedException>(() => ((IList<TransportKind>)TransportKinds.AllowedFor(item.Link.Item)).Add(TransportKind.Pumped));
        }

        [TestMethod]
        public void Editor_SetsByNameAndUnknownNameClears() {
            Rig rig = BuildItemRig();
            IBelt express = TestPrototypeFactory.Belt("express-transport-belt", 45);
            TestDataCacheHelper.RegisterBelt(rig.Cache, express);
            TestDataCacheHelper.RegisterBelt(rig.Cache, TestPrototypeFactory.Belt("transport-belt", 15));
            var session = GraphSessionTestHelper.AttachSession(rig.Graph);
            LinkId id = session.View.Links.Select(l => l.Id).First(i => session.TryGetDomainLink(i, out NodeLink? domain) && domain == rig.Link);
            IProductionGraphEditor editor = session.Editor;

            editor.SetLinkBelt(id, "express-transport-belt");
            Assert.AreSame(express, rig.Link.Belt);
            editor.SetLinkBelt(id, "missing");
            Assert.IsNull(rig.Link.Belt);

            editor.SetLinkFixedCount(id, 5);
            Assert.AreEqual(5, rig.Link.FixedLanes);
            editor.SetLogisticsDefaults("express-transport-belt", null, null, TransportKind.Pumped);
            Assert.AreSame(express, rig.Graph.DefaultBelt);
            Assert.AreEqual(TransportKind.Pumped, rig.Graph.DefaultFluidTransport);
        }
    }
}
