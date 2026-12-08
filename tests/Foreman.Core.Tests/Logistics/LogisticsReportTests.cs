using Foreman;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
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
    public class LogisticsReportTests : ForemanTestBase {
        private static readonly IBelt Belt15 = TestPrototypeFactory.Belt("transport-belt", 15);
        private static readonly IBelt Belt30 = TestPrototypeFactory.Belt("fast-transport-belt", 30);
        private static readonly IInserter Fast = TestPrototypeFactory.Inserter("fast-inserter", 0.04);
        private static readonly IPump Pump1200 = TestPrototypeFactory.Pump("pump", 1200);

        private sealed class Rig {
            public required ProductionGraph Graph { get; init; }
            public required GraphSessionTestHelper.TestContext Context { get; init; }
            public required RecipeNode Node { get; init; }
            public required List<NodeLink> Links { get; init; }

            public LogisticsReport Report => Graph.Logistics;

            public void Rates(params double[] rates) {
                for (int i = 0; i < rates.Length; i++)
                    Links[i].ThroughputPerSec = rates[i];
                Graph.RecomputeLogistics();
            }
        }

        private static ProductionGraph NewGraph(GraphSessionTestHelper.TestContext ctx) {
            ProductionGraph graph = ctx.NewGraph();
            graph.DefaultBelt = Belt15;
            graph.DefaultInserter = Fast;
            graph.DefaultPump = Pump1200;
            return graph;
        }

        private static RecipeNode AddRecipe(GraphSessionTestHelper.TestContext ctx, ProductionGraph graph, string name, double amount, params string[] inputs) {
            var recipe = new RecipePrototype(ctx.Cache, name, name, ctx.Subgroup, "z");
            TestPrototypeFactory.SetRecipeTime(recipe, 1);
            TestPrototypeFactory.LinkRecipeAndAssembler(recipe, (AssemblerPrototype)TestPrototypeFactory.CreateTestAssembler(ctx.Cache));
            TestDataCacheHelper.RegisterRecipe(ctx.Cache, recipe);
            foreach (string input in inputs)
                recipe.InternalOneWayAddIngredient(IsFluid(input) ? TestDataCacheHelper.GetOrCreateFluid(ctx.Cache, ctx.Subgroup, input) : TestDataCacheHelper.GetOrCreateItem(ctx.Cache, ctx.Subgroup, input), amount);
            recipe.InternalOneWayAddProduct(TestDataCacheHelper.GetOrCreateItem(ctx.Cache, ctx.Subgroup, name + "-product"), 1, 0);
            return graph.CreateRecipeNode(new RecipeQualityPair(recipe, ctx.Quality), Point.Empty);
        }

        private static bool IsFluid(string name) => name.StartsWith("fluid", System.StringComparison.Ordinal);

        private static NodeLink Supply(GraphSessionTestHelper.TestContext ctx, ProductionGraph graph, RecipeNode consumer, string input) {
            ItemQualityPair pair = ctx.Item(input);
            return graph.CreateLink(graph.CreateSupplierNode(pair, Point.Empty), consumer, pair, LinkRouting.Rounded);
        }

        private static Rig Build(double amount, params string[] inputs) {
            GraphSessionTestHelper.TestContext ctx = GraphSessionTestHelper.CreateContext();
            ProductionGraph graph = NewGraph(ctx);
            RecipeNode node = AddRecipe(ctx, graph, "recipe", amount, inputs);
            List<NodeLink> links = [.. inputs.Select(i => Supply(ctx, graph, node, i))];
            return new Rig { Graph = graph, Context = ctx, Node = node, Links = links };
        }

        private static ResearchState Research(params (ResearchField Field, double Value)[] values) {
            Dictionary<ResearchField, double> map = [];
            foreach ((ResearchField field, double value) in values)
                map[field] = value;
            return new ResearchState(null, map, map, new Dictionary<string, double>(), new Dictionary<string, double>(), []);
        }

        private static void SetBuildings(RecipeNode node, double buildings) {
            node.SetSolvedRate(buildings / node.CraftingFactoryRate());
        }

        [TestMethod]
        public void Report_TwoLoneLanes_Share() {
            Rig rig = Build(1, "a", "b");
            rig.Rates(3, 5);

            LinkCount first = rig.Report.For(rig.Links[0])!, second = rig.Report.For(rig.Links[1])!;
            Assert.AreEqual(1, first.Lanes);
            Assert.AreEqual(1, second.Lanes);
            Assert.AreSame(rig.Links[1], first.SharesWith);
            Assert.AreSame(rig.Links[0], second.SharesWith);
        }

        [TestMethod]
        public void Report_ThreeLanes_TakeTwoBelts() {
            Rig rig = Build(1, "a", "b", "c");
            rig.Rates(6, 5, 4);

            Assert.AreSame(rig.Links[1], rig.Report.For(rig.Links[0])!.SharesWith);
            Assert.AreSame(rig.Links[0], rig.Report.For(rig.Links[1])!.SharesWith);
            Assert.IsNull(rig.Report.For(rig.Links[2])!.SharesWith);
        }

        [TestMethod]
        public void Report_OwnBelt_Excluded() {
            Rig rig = Build(1, "a", "b", "c");
            rig.Links[0].Controller.SetOwnBelt(true);
            rig.Rates(6, 5, 4);

            Assert.IsNull(rig.Report.For(rig.Links[0])!.SharesWith);
            Assert.AreSame(rig.Links[2], rig.Report.For(rig.Links[1])!.SharesWith);
            Assert.AreSame(rig.Links[1], rig.Report.For(rig.Links[2])!.SharesWith);
        }

        [TestMethod]
        public void Report_DifferentBeltOrStacked_DoNotPair() {
            Rig differentBelt = Build(1, "a", "b");
            differentBelt.Links[0].Controller.SetBelt(Belt30);
            differentBelt.Rates(3, 5);
            Rig stacked = Build(1, "a", "b");
            stacked.Links[0].Controller.SetStacked(true);
            stacked.Rates(3, 5);

            Assert.IsNull(differentBelt.Report.For(differentBelt.Links[0])!.SharesWith);
            Assert.IsNull(differentBelt.Report.For(differentBelt.Links[1])!.SharesWith);
            Assert.IsNull(stacked.Report.For(stacked.Links[0])!.SharesWith);
            Assert.IsNull(stacked.Report.For(stacked.Links[1])!.SharesWith);
        }

        [TestMethod]
        public void Report_ProducerOutputsNotPaired() {
            GraphSessionTestHelper.TestContext ctx = GraphSessionTestHelper.CreateContext();
            ProductionGraph graph = NewGraph(ctx);
            RecipeNode one = AddRecipe(ctx, graph, "one", 1, "ore");
            RecipeNode two = AddRecipe(ctx, graph, "two", 1, "ore");
            ItemQualityPair ore = ctx.Item("ore");
            BaseNode supplier = graph.CreateSupplierNode(ore, Point.Empty);
            NodeLink first = graph.CreateLink(supplier, one, ore, LinkRouting.Rounded);
            NodeLink second = graph.CreateLink(supplier, two, ore, LinkRouting.Rounded);
            first.ThroughputPerSec = 3;
            second.ThroughputPerSec = 3;
            graph.RecomputeLogistics();

            Assert.IsNull(graph.Logistics.For(first)!.SharesWith);
            Assert.IsNull(graph.Logistics.For(second)!.SharesWith);
        }

        [TestMethod]
        public void Report_Pumped_And_Pipeline() {
            Rig pumped = Build(1, "fluid-a");
            pumped.Links[0].Controller.SetTransport(TransportKind.Pumped);
            pumped.Rates(1800);
            Rig over = Build(1, "fluid-a");
            over.Links[0].Controller.SetTransport(TransportKind.Pipeline);
            over.Rates(6200);
            Rig under = Build(1, "fluid-a");
            under.Links[0].Controller.SetTransport(TransportKind.Pipeline);
            under.Rates(1200);

            LinkCount count = pumped.Report.For(pumped.Links[0])!;
            Assert.AreEqual(TransportKind.Pumped, count.Kind);
            Assert.AreSame(Pump1200, count.Pump);
            Assert.AreEqual(2, count.Pumps);
            Assert.IsTrue(over.Report.For(over.Links[0])!.PipeLimitExceeded);
            Assert.IsFalse(under.Report.For(under.Links[0])!.PipeLimitExceeded);
            Assert.AreEqual(0, under.Report.For(under.Links[0])!.Pumps);
        }

        [TestMethod]
        public void Report_TrainAndBots_NoCounts() {
            Rig rig = Build(1, "a", "b");
            rig.Links[0].Controller.SetTransport(TransportKind.Train);
            rig.Links[1].Controller.SetTransport(TransportKind.Bots);
            rig.Rates(40, 40);

            LinkCount train = rig.Report.For(rig.Links[0])!, bots = rig.Report.For(rig.Links[1])!;
            Assert.AreEqual(TransportKind.Train, train.Kind);
            Assert.AreEqual(TransportKind.Bots, bots.Kind);
            foreach (LinkCount count in new[] { train, bots }) {
                Assert.AreEqual(0, count.Lanes);
                Assert.AreEqual(0, count.Pumps);
                Assert.IsNull(count.Belt);
                Assert.IsNull(count.Pump);
                Assert.IsNull(count.SharesWith);
            }
        }

        [TestMethod]
        public void Report_InserterPerMachine_AndTotal() {
            Rig rig = Build(2, "ore");
            SetBuildings(rig.Node, 8);
            rig.Graph.RecomputeLogistics();

            InputInserterCount input = rig.Report.For(rig.Node, rig.Context.Item("ore"))!;
            Assert.AreEqual(16, input.RatePerSec, 1e-9);
            Assert.AreEqual(2, input.RatePerMachine, 1e-9);
            Assert.AreEqual(2.5, input.InserterRate, 1e-9);
            Assert.AreEqual(1, input.PerMachine);
            Assert.AreEqual(8, input.Total);

            rig.Graph.Research = Research((ResearchField.InserterStackBonus, 2));
            SetBuildings(rig.Node, 8);
            rig.Graph.RecomputeLogistics();

            Assert.AreEqual(7.5, rig.Report.For(rig.Node, rig.Context.Item("ore"))!.InserterRate, 1e-9);
        }

        [TestMethod]
        public void Report_UnderOneBuilding_SizesInsertersForTheSingleMachineLoad() {
            Rig rig = Build(10, "ore");
            SetBuildings(rig.Node, 0.1);
            rig.Graph.RecomputeLogistics();

            InputInserterCount input = rig.Report.For(rig.Node, rig.Context.Item("ore"))!;
            Assert.AreEqual(1, input.RatePerSec, 1e-9);
            Assert.AreEqual(1, input.RatePerMachine, 1e-9);
            Assert.AreEqual(1, input.PerMachine);
            Assert.AreEqual(1, input.Total);
        }

        [TestMethod]
        public void Report_PartialLastBuilding_KeepsFullMachineLoad() {
            Rig rig = Build(10, "ore");
            SetBuildings(rig.Node, 1.5);
            rig.Graph.RecomputeLogistics();

            InputInserterCount input = rig.Report.For(rig.Node, rig.Context.Item("ore"))!;
            Assert.AreEqual(10, input.RatePerMachine, 1e-9);
            Assert.AreEqual(4, input.PerMachine);
            Assert.AreEqual(8, input.Total);
        }

        [TestMethod]
        public void Report_InserterRateWithinEpsilonOfWholeCount_DoesNotRoundUp() {
            Rig rig = Build(2.5, "ore");
            SetBuildings(rig.Node, 8);
            rig.Node.SetSolvedRate(rig.Node.ActualRatePerSec * (1 + 5e-9));
            rig.Graph.RecomputeLogistics();

            InputInserterCount input = rig.Report.For(rig.Node, rig.Context.Item("ore"))!;
            Assert.AreEqual(1, input.PerMachine);
            Assert.AreEqual(8, input.Total);
        }

        [TestMethod]
        public void Report_FixedInsertersRaiseBuildings() {
            Rig rig = Build(7.5, "ore");
            ((RecipeNodeController)rig.Node.Controller).SetInputFixedInserters(rig.Context.Item("ore"), 2);
            SetBuildings(rig.Node, 8);
            rig.Graph.RecomputeLogistics();

            InputInserterCount input = rig.Report.For(rig.Node, rig.Context.Item("ore"))!;
            Assert.AreEqual(2, input.PerMachine);
            Assert.AreEqual(12, input.Buildings, 1e-6);
            Assert.AreEqual(8, input.BuildingsWithoutCap, 1e-6);
            Assert.AreEqual(24, input.Total);
            Assert.IsTrue(input.IsLimited);
        }

        [TestMethod]
        public void Report_TinyOverrun_IsNotAUnit() {
            Rig rig = Build(1, "a");
            rig.Links[0].OverrunPerSec = 1e-6;
            rig.Graph.RecomputeLogistics();

            Assert.AreEqual(0, rig.Report.For(rig.Links[0])!.OverrunUnits);

            rig.Links[0].OverrunPerSec = 0.5;
            rig.Graph.RecomputeLogistics();

            Assert.AreEqual(1, rig.Report.For(rig.Links[0])!.OverrunUnits);
        }

        [TestMethod]
        public void Report_FixedLanesLink_IsNotShared() {
            Rig rig = Build(1, "a", "b");
            rig.Links[0].Controller.SetFixedLanes(1);
            rig.Rates(3, 5);

            Assert.IsNull(rig.Report.For(rig.Links[0])!.SharesWith);
            Assert.IsNull(rig.Report.For(rig.Links[1])!.SharesWith);
        }

        [TestMethod]
        public void Report_MixedStackedFeed_UsesUnstackedInserter() {
            Rig rig = Build(1, "ore");
            ItemQualityPair ore = rig.Context.Item("ore");
            NodeLink second = rig.Graph.CreateLink(rig.Graph.CreateSupplierNode(ore, Point.Empty), rig.Node, ore, LinkRouting.Rounded);
            rig.Graph.DefaultInserter = TestPrototypeFactory.Inserter("stack-inserter", 0.04, bulk: true, maxBeltStack: 2);
            rig.Graph.Research = Research((ResearchField.BeltStackBonus, 1), (ResearchField.BulkInserterCapacityBonus, 3));
            rig.Links[0].Controller.SetStacked(true);
            SetBuildings(rig.Node, 1);
            rig.Graph.RecomputeLogistics();
            int mixedHand = rig.Report.For(rig.Node, ore)!.Hand;

            second.Controller.SetStacked(true);
            rig.Graph.RecomputeLogistics();

            Assert.AreEqual(4, mixedHand);
            Assert.AreEqual(2, rig.Report.For(rig.Node, ore)!.Hand);
        }

        [TestMethod]
        public void Report_NoInserter_FixedCountReportsZero() {
            Rig rig = Build(1, "ore");
            rig.Graph.DefaultInserter = null;
            ((RecipeNodeController)rig.Node.Controller).SetInputFixedInserters(rig.Context.Item("ore"), 3);
            SetBuildings(rig.Node, 4);
            rig.Graph.RecomputeLogistics();

            InputInserterCount input = rig.Report.For(rig.Node, rig.Context.Item("ore"))!;
            Assert.AreEqual(0, input.PerMachine);
            Assert.AreEqual(0, input.Total);
            Assert.AreEqual(3, input.Fixed);
        }

        [TestMethod]
        public void Report_NoLogisticsData() {
            GraphSessionTestHelper.TestContext ctx = GraphSessionTestHelper.CreateContext();
            ProductionGraph graph = ctx.NewGraph();
            RecipeNode node = AddRecipe(ctx, graph, "recipe", 1, "ore");
            NodeLink link = Supply(ctx, graph, node, "ore");
            link.ThroughputPerSec = 20;
            SetBuildings(node, 4);
            graph.RecomputeLogistics();

            LinkCount count = graph.Logistics.For(link)!;
            Assert.IsNull(count.Belt);
            Assert.AreEqual(0, count.Lanes);
            InputInserterCount input = graph.Logistics.For(node, ctx.Item("ore"))!;
            Assert.IsNull(input.Inserter);
            Assert.AreEqual(0, input.PerMachine);
            Assert.AreEqual(0, input.Total);
        }

        [TestMethod]
        public void Report_StaleAfterFailedSolve() {
            Rig stale = Build(1, "ore");
            foreach (BaseNode node in stale.Graph.Nodes) {
                node.SolveState = NodeSolveState.Current;
                node.MarkSolveStale();
            }
            stale.Graph.RecomputeLogistics();
            Rig never = Build(1, "ore");
            never.Graph.RecomputeLogistics();

            Assert.IsTrue(stale.Report.Links.All(l => l.Stale));
            Assert.IsTrue(stale.Report.Inputs.All(i => i.Stale));
            Assert.IsFalse(stale.Report.Links.Any(l => l.NeverSolved));
            Assert.IsTrue(never.Report.Links.All(l => l.NeverSolved));
        }

        [TestMethod]
        public void Report_AutoChange_RecomputesWithoutSolve() {
            GraphBuilder.BuiltData data = GraphSessionTestHelper.BuildSimpleChain();
            data.Graph.DefaultBelt = Belt15;
            data.Solve();
            NodeLink link = data.Graph.NodeLinks.First(l => l.ConsumerNode is RecipeNode);
            (_, _, List<string> events) = SolveWiring.Wire(data.Graph);
            link.ThroughputPerSec = 10;
            data.Graph.RecomputeLogistics();
            int solves = events.Count(e => e == "started");
            Assert.AreEqual(15, data.Graph.Logistics.For(link)!.CapacityPerSec, 1e-9);

            data.Graph.Research = Research((ResearchField.BeltStackBonus, 3));
            data.Graph.RecomputeLogistics();
            solves = events.Count(e => e == "started");
            link.Controller.SetStacked(true);

            Assert.IsTrue(data.Graph.Logistics.For(link)!.StackApplied);
            Assert.AreEqual(60, data.Graph.Logistics.For(link)!.CapacityPerSec, 1e-9);
            Assert.AreEqual(solves, events.Count(e => e == "started"));
        }
    }
}
