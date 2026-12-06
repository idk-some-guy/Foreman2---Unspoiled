using Foreman;
using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Nodes;
using Foreman.Models.Research;
using Foreman.Core.Tests.Graph;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Foreman.Core.Tests.Logistics {
    [TestClass]
    public class LogisticsSolverTests : ForemanTestBase {
        private static readonly IBelt Belt15 = TestPrototypeFactory.Belt("transport-belt", 15);
        private static readonly IBelt Belt30 = TestPrototypeFactory.Belt("fast-transport-belt", 30);
        private static readonly IInserter Fast = TestPrototypeFactory.Inserter("fast-inserter", 0.04);
        private static readonly IPump Pump1200 = TestPrototypeFactory.Pump("pump", 1200);

        private static (GraphBuilder.BuiltData Data, NodeLink Link) PlateLink(float target, IBelt belt) {
            GraphBuilder builder = GraphBuilder.Create();
            builder.Link(builder.Supply("Plate"), builder.Consumer("Plate").Target(target));
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.DefaultBelt = belt;
            return (data, data.Graph.NodeLinks.Single());
        }

        private static (GraphBuilder.BuiltData Data, RecipeNode Node, ItemQualityPair Ore) OreRecipe(float consumerTarget) {
            GraphBuilder builder = GraphBuilder.Create();
            builder.Link(
                builder.Supply("Ore"),
                builder.Recipe().Input("Ore", 7.5f).Output("Plate", 1),
                builder.Consumer("Plate").Target(consumerTarget));
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.DefaultInserter = Fast;
            RecipeNode node = data.Graph.Nodes.OfType<RecipeNode>().Single();
            return (data, node, node.ItemInputs.Single());
        }

        private static ResearchState Research(params (ResearchField Field, double Value)[] values) {
            Dictionary<ResearchField, double> map = [];
            foreach ((ResearchField field, double value) in values)
                map[field] = value;
            return new ResearchState(null, map, map, new Dictionary<string, double>(), new Dictionary<string, double>(), []);
        }

        [TestMethod]
        public void FixedLanes_Satisfied_NoOverrun() {
            (GraphBuilder.BuiltData data, NodeLink link) = PlateLink(6, Belt15);

            link.Controller.SetFixedLanes(1);

            Assert.AreEqual(6, link.ThroughputPerSec, 1e-6);
            Assert.AreEqual(0, link.OverrunPerSec, 1e-9);
            Assert.AreEqual(0, data.Graph.Logistics.For(link)!.OverrunUnits);
        }

        [TestMethod]
        public void FixedLanes_Overrun_ReportedAndSolves() {
            (GraphBuilder.BuiltData data, NodeLink link) = PlateLink(60, Belt30);

            link.Controller.SetFixedLanes(2);

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.AreEqual(60, link.ThroughputPerSec, 1e-6);
            Assert.AreEqual(30, link.OverrunPerSec, 1e-6);
            Assert.AreEqual(2, data.Graph.Logistics.For(link)!.OverrunUnits);
            Assert.AreEqual(60, data.ConsumedRate("Plate"), 1e-3);
        }

        [TestMethod]
        public void FixedLanes_MovesFlowToParallelLink() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SingletonNodeBuilder consumer = builder.Consumer("Plate").Target(20);
            builder.Link(builder.Supply("Plate"), consumer);
            builder.Link(builder.Supply("Plate"), consumer);
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.DefaultBelt = Belt15;
            NodeLink[] links = [.. data.Graph.NodeLinks];

            links[0].Controller.SetFixedLanes(1);

            Assert.AreEqual(2, links.Length);
            Assert.IsLessThanOrEqualTo(7.5 + 1e-6, links[0].ThroughputPerSec);
            Assert.AreEqual(20, links[0].ThroughputPerSec + links[1].ThroughputPerSec, 1e-6);
            Assert.AreEqual(0, links[0].OverrunPerSec, 1e-9);
            Assert.AreEqual(0, links[1].OverrunPerSec, 1e-9);
        }

        [TestMethod]
        public void FixedPumps_Overrun() {
            GraphSessionTestHelper.TestContext ctx = GraphSessionTestHelper.CreateContext();
            ProductionGraph graph = ctx.NewGraph();
            graph.DefaultPump = Pump1200;
            var steam = new ItemQualityPair(TestDataCacheHelper.GetOrCreateFluid(ctx.Cache, ctx.Subgroup, "steam"), ctx.Quality);
            BaseNode supplier = graph.CreateSupplierNode(steam, Point.Empty);
            BaseNode consumer = graph.CreateConsumerNode(steam, Point.Empty);
            NodeLink link = graph.CreateLink(supplier, consumer, steam, LinkRouting.Rounded);
            consumer.Controller.SetRateType(RateType.Manual);
            consumer.Controller.SetDesiredSetValue(1800);

            link.Controller.SetTransport(TransportKind.Pumped);
            link.Controller.SetFixedPumps(1);

            Assert.AreEqual(1800, link.ThroughputPerSec, 1e-6);
            Assert.AreEqual(600, link.OverrunPerSec, 1e-6);
            Assert.AreEqual(1, graph.Logistics.For(link)!.OverrunUnits);
        }

        [TestMethod]
        public void FixedLanes_OnTrainLink_AddsNoBound() {
            (GraphBuilder.BuiltData _, NodeLink link) = PlateLink(20, Belt15);
            link.Controller.SetFixedLanes(1);
            Assert.AreEqual(12.5, link.OverrunPerSec, 1e-6);

            link.Controller.SetTransport(TransportKind.Train);

            Assert.AreEqual(0, link.OverrunPerSec, 1e-9);
            Assert.AreEqual(20, link.ThroughputPerSec, 1e-6);
            Assert.AreEqual(1, link.FixedLanes);

            link.Controller.SetTransport(TransportKind.Belt);

            Assert.AreEqual(12.5, link.OverrunPerSec, 1e-6);
        }

        [TestMethod]
        public void FixedInserters_AutoNode_RaisesBuildingCount() {
            (GraphBuilder.BuiltData data, RecipeNode node, ItemQualityPair ore) = OreRecipe(8);
            data.Solve();
            Assert.AreEqual(8, node.ActualSetValue, 1e-6);

            ((RecipeNodeController)node.Controller).SetInputFixedInserters(ore, 2);

            Assert.AreEqual(12, node.ActualSetValue, 1e-6);
            Assert.AreEqual(8, data.ConsumedRate("Plate"), 1e-3);
            Assert.IsTrue(node.IsInserterLimited);
            Assert.IsFalse(node.IsInserterShort);
        }

        [TestMethod]
        public void FixedInserters_FixedBuildings_ShortNotInfeasible() {
            (GraphBuilder.BuiltData data, RecipeNode node, ItemQualityPair ore) = OreRecipe(0);
            var controller = (RecipeNodeController)node.Controller;
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(8);
            controller.SetInputFixedInserters(ore, 2);

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.IsTrue(node.ManualRateNotMet());
            Assert.IsTrue(node.IsInserterShort);
            Assert.AreEqual(8, node.ActualSetValue, 1e-6);
        }

        [TestMethod]
        public void FixedInserters_FixedBuildings_EnoughInserters_NotShort() {
            (GraphBuilder.BuiltData data, RecipeNode node, ItemQualityPair ore) = OreRecipe(0);
            var controller = (RecipeNodeController)node.Controller;
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(8);
            controller.SetInputFixedInserters(ore, 3);

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.IsFalse(node.ManualRateNotMet());
            Assert.IsFalse(node.IsInserterShort);
            Assert.AreEqual(8, node.ActualSetValue, 1e-6);
        }

        [TestMethod]
        public void FixedInserters_ActivePowerFollowsCraftingBuildings_DrainFollowsBuildings() {
            (GraphBuilder.BuiltData data, RecipeNode node, ItemQualityPair ore) = OreRecipe(8);
            var assembler = (AssemblerPrototype)node.SelectedAssembler.Assembler;
            assembler.EnergyDrainInternal = 10;
            assembler.EnergyConsumptionInternal[node.SelectedAssembler.Quality] = 100;

            ((RecipeNodeController)node.Controller).SetInputFixedInserters(ore, 2);

            Assert.AreEqual(12, node.ActualSetValue, 1e-6);
            Assert.AreEqual(12 * 10 + 8 * 100, node.GetTotalAssemblerElectricalConsumption(), 1e-3);
        }

        [TestMethod]
        public void FixedInserters_TwoInputs_TakeTheLargerBuildingCount() {
            GraphBuilder builder = GraphBuilder.Create();
            var recipe = builder.Recipe().Input("A", 6.25f).Input("B", 7.5f).Output("Plate", 1);
            builder.Link(builder.Supply("A"), recipe, builder.Consumer("Plate").Target(8));
            builder.Link(builder.Supply("B"), recipe);
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.DefaultInserter = Fast;
            RecipeNode node = data.Graph.Nodes.OfType<RecipeNode>().Single();
            var controller = (RecipeNodeController)node.Controller;

            foreach (ItemQualityPair input in node.ItemInputs)
                controller.SetInputFixedInserters(input, 2);

            Assert.AreEqual(12, node.ActualSetValue, 1e-6);
        }

        [TestMethod]
        public void FixedInserters_UnsolvedNode_IsNotLimited() {
            (GraphBuilder.BuiltData _, RecipeNode node, ItemQualityPair ore) = OreRecipe(8);
            node.SetSolvedRate(0);
            ((RecipeNodeController)node.Controller).SetInputFixedInserters(ore, 2);
            node.SetSolvedRate(0);

            Assert.IsFalse(node.IsInserterLimited);
            Assert.IsFalse(node.IsInserterShort);
        }

        [TestMethod]
        public void FixedInserters_OnManualNode_RequestsOneSolveWithCeiling() {
            (GraphBuilder.BuiltData data, RecipeNode node, ItemQualityPair ore) = OreRecipe(0);
            var controller = (RecipeNodeController)node.Controller;
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(8);
            (ManualTaskScheduler worker, ManualSyncContext context, List<string> events) = SolveWiring.Wire(data.Graph);

            controller.SetInputFixedInserters(ore, 2);
            worker.RunAll();
            context.RunAll();

            Assert.AreEqual(1, events.Count(e => e == "started"));
            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.AreEqual(8, node.ActualSetValue, 1e-6);
            Assert.IsTrue(node.IsInserterShort);
        }

        private static (GraphBuilder.BuiltData Data, RecipeNode Node, NodeLink Link, ItemQualityPair Ore) StackedFeedNode(RateType rateType) {
            (GraphBuilder.BuiltData data, RecipeNode node, ItemQualityPair ore) = OreRecipe(0);
            data.Graph.DefaultInserter = TestPrototypeFactory.Inserter("bulk-inserter", 0.04, bulk: true, maxBeltStack: 2);
            data.Graph.Research = Research((ResearchField.BulkInserterCapacityBonus, 10), (ResearchField.BeltStackBonus, 1));
            var controller = (RecipeNodeController)node.Controller;
            controller.SetRateType(rateType);
            controller.SetDesiredSetValue(8);
            controller.SetInputFixedInserters(ore, 1);
            data.Solve();
            return (data, node, node.InputLinks.Single(), ore);
        }

        [TestMethod]
        public void StackedToggle_AutoLaneLinkIntoFixedInserters_RequestsOneSolveAndMovesCeiling() {
            (GraphBuilder.BuiltData data, RecipeNode node, NodeLink link, _) = StackedFeedNode(RateType.Manual);
            double before = node.ActualRatePerSec;
            (ManualTaskScheduler worker, ManualSyncContext context, List<string> events) = SolveWiring.Wire(data.Graph);

            link.Controller.SetStacked(true);
            worker.RunAll();
            context.RunAll();

            Assert.AreEqual(1, events.Count(e => e == "started"));
            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.AreEqual(8, before, 1e-6);
            Assert.AreEqual(16.0 / 3, node.ActualRatePerSec, 1e-6);
        }

        [TestMethod]
        public void StackedToggle_AutoInserterConsumer_RecomputesWithoutSolve() {
            (GraphBuilder.BuiltData data, RecipeNode node, ItemQualityPair ore) = OreRecipe(8);
            data.Graph.DefaultInserter = TestPrototypeFactory.Inserter("bulk-inserter", 0.04, bulk: true, maxBeltStack: 2);
            data.Graph.Research = Research((ResearchField.BulkInserterCapacityBonus, 10), (ResearchField.BeltStackBonus, 1));
            data.Solve();
            int before = data.Graph.Logistics.For(node, ore)!.PerMachine;
            (ManualTaskScheduler worker, ManualSyncContext context, List<string> events) = SolveWiring.Wire(data.Graph);

            node.InputLinks.Single().Controller.SetStacked(true);
            worker.RunAll();
            context.RunAll();

            Assert.AreEqual(0, events.Count(e => e == "started"));
            Assert.IsTrue(data.Graph.Logistics.For(node, ore)!.PerMachine > before);
        }

        [TestMethod]
        public void NoFixedValues_SolveUnchanged() {
            GraphBuilder builder = GraphBuilder.Create();
            builder.Link(
                builder.Supply("Ore"),
                builder.Recipe("plate-recipe").Input("Ore", 2).Output("Plate", 1),
                builder.Recipe("gear-recipe").Input("Plate", 2).Output("Gear", 1),
                builder.Consumer("Gear").Target(5));
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.DefaultBelt = Belt15;
            data.Graph.DefaultInserter = Fast;

            data.Solve();

            Assert.AreEqual(20, data.SupplyRate("Ore"), 1e-3);
            Assert.AreEqual(10, data.RecipeRate("plate-recipe"), 1e-3);
            Assert.AreEqual(5, data.RecipeRate("gear-recipe"), 1e-3);
            Assert.IsTrue(data.Graph.NodeLinks.All(l => l.OverrunPerSec == 0));
        }

        [TestMethod]
        public void ResearchChange_WithFixedLanes_Resolves() {
            (GraphBuilder.BuiltData data, NodeLink link) = PlateLink(20, Belt15);
            (ManualTaskScheduler worker, ManualSyncContext context, List<string> events) = SolveWiring.Wire(data.Graph);
            link.Controller.SetStacked(true);
            link.Controller.SetFixedLanes(1);
            worker.RunAll();
            context.RunAll();
            Assert.AreEqual(12.5, link.OverrunPerSec, 1e-6);
            int solves = events.Count(e => e == "started");

            data.Graph.Research = Research((ResearchField.BeltStackBonus, 3));
            worker.RunAll();
            context.RunAll();

            Assert.AreEqual(solves + 1, events.Count(e => e == "started"));
            Assert.AreEqual(30, LogisticsMath.LinkBound(link, data.Graph.Research)!.Value, 1e-9);
            Assert.AreEqual(20, link.ThroughputPerSec, 1e-6);
            Assert.AreEqual(0, link.OverrunPerSec, 1e-9);
        }
    }
}
