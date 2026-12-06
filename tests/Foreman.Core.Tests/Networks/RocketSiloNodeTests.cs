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
    public class RocketSiloNodeTests : ForemanTestBase {
        private static void FeedIngredients(GraphBuilder builder, GraphBuilder.ProductionNodeBuilder node) {
            foreach (string name in new[] { "rocket-fuel", "low-density-structure", "processing-unit" })
                builder.Link(builder.Supply(name), node);
        }

        private static double Carried(BaseNode node, string item) =>
            node.InputLinks.Where(l => l.Item.Item!.Name == item).Sum(l => l.ThroughputPerSec);

        [TestMethod]
        public void Silo_NoCargo_MatchesRecipeNode() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo();
            GraphBuilder.RecipeBuilder plain = builder.Recipe("plain-part").SetTime(3)
                .Input("rocket-fuel", 10).Input("low-density-structure", 5).Input("processing-unit", 2).Output("rocket-part", 1);
            FeedIngredients(builder, silo);
            FeedIngredients(builder, plain);
            builder.Link(silo, builder.Consumer("rocket-part").Target(0.5f));
            builder.Link(plain, builder.Consumer("rocket-part").Target(0.5f));
            GraphBuilder.BuiltData data = builder.Build();
            data.Solve();

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.AreEqual(plain.BuiltNode.ActualRatePerSec, silo.BuiltNode.ActualRatePerSec, 1e-9);
            Assert.AreEqual(plain.BuiltNode.ActualSetValue, silo.BuiltNode.ActualSetValue, 1e-9);
            CollectionAssert.AreEqual(plain.BuiltNode.Inputs.Select(i => i.Item!.Name).ToList(), silo.BuiltNode.Inputs.Select(i => i.Item!.Name).ToList());
            CollectionAssert.AreEqual(plain.BuiltNode.Outputs.Select(i => i.Item!.Name).ToList(), silo.BuiltNode.Outputs.Select(i => i.Item!.Name).ToList());
            Assert.AreEqual(0.5, silo.BuiltNode.ActualRatePerSec, 1e-9);
        }

        [TestMethod]
        public void Silo_Cargo_Terminal() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            FeedIngredients(builder, silo);
            builder.Link(builder.Supply("plate"), silo);
            GraphBuilder.BuiltData data = builder.Build();
            ((RocketSiloNodeController)silo.BuiltNode.Controller).SetCargoRate(silo.Pair("plate"), new CargoRate(RateType.Manual, 10));
            data.Solve();

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.IsTrue(silo.BuiltNode.HasCargo);
            Assert.AreEqual(0, silo.BuiltNode.Outputs.Count());
            Assert.AreEqual(10, Carried(silo.BuiltNode, "plate"), 1e-6);
            Assert.AreEqual(0.01, silo.BuiltNode.RocketsPerSecond, 1e-9);
            Assert.AreEqual(0.5, silo.BuiltNode.ActualRatePerSec, 1e-6);
            Assert.AreEqual(5, Carried(silo.BuiltNode, "rocket-fuel"), 1e-6);
            Assert.AreEqual(2.5, Carried(silo.BuiltNode, "low-density-structure"), 1e-6);
            Assert.AreEqual(1, Carried(silo.BuiltNode, "processing-unit"), 1e-6);
            Assert.AreEqual(1.5, silo.BuiltNode.ActualSetValue, 1e-6);
        }

        [TestMethod]
        public void Silo_CargoAuto_TakesWhatIsFed() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            FeedIngredients(builder, silo);
            builder.Link(builder.Supply("plate"), silo);
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.PullOutputNodes = true;
            var controller = (RocketSiloNodeController)silo.BuiltNode.Controller;
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(1.5f);
            data.Solve();

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.AreEqual(10, Carried(silo.BuiltNode, "plate"), 1e-6);
            Assert.AreEqual(0.01, silo.BuiltNode.RocketsPerSecond, 1e-9);
        }

        [TestMethod]
        public void Silo_FixedCount_CapsRockets() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            FeedIngredients(builder, silo);
            builder.Link(builder.Supply("plate"), silo);
            GraphBuilder.BuiltData data = builder.Build();
            var controller = (RocketSiloNodeController)silo.BuiltNode.Controller;
            controller.SetCargoRate(silo.Pair("plate"), new CargoRate(RateType.Manual, 100));
            controller.SetRateType(RateType.Manual);
            controller.SetDesiredSetValue(1);
            data.Solve();

            Assert.AreEqual(0, data.Graph.LastSolveFailures.Count);
            Assert.AreEqual(1d / 150, silo.BuiltNode.RocketsPerSecond, 1e-6);
            Assert.AreEqual(1, silo.BuiltNode.ActualSetValue, 1e-6);

            GraphBuilder productive = GraphBuilder.Create();
            GraphBuilder.SiloBuilder boosted = productive.Silo().Launchable("plate");
            FeedIngredients(productive, boosted);
            productive.Link(productive.Supply("plate"), boosted);
            GraphBuilder.BuiltData boostedData = productive.Build();
            boosted.BuiltNode.ExtraProductivityBonus = 0.5;
            var boostedController = (RocketSiloNodeController)boosted.BuiltNode.Controller;
            boostedController.SetCargoRate(boosted.Pair("plate"), new CargoRate(RateType.Manual, 100));
            boostedController.SetRateType(RateType.Manual);
            boostedController.SetDesiredSetValue(1);
            boostedData.Solve();

            Assert.AreEqual(0, boostedData.Graph.LastSolveFailures.Count);
            Assert.AreEqual(1d / 100, boosted.BuiltNode.RocketsPerSecond, 1e-6);
        }

        [TestMethod]
        public void Silo_IngredientLinked_IsPartInputNotCargo() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo();
            FeedIngredients(builder, silo);
            GraphBuilder.BuiltData data = builder.Build();

            Assert.AreEqual(0, silo.BuiltNode.CargoItems.Count);
            Assert.IsFalse(silo.BuiltNode.HasCargo);
            Assert.AreEqual(3, silo.BuiltNode.InputLinks.Count);
            Assert.IsTrue(silo.BuiltNode.Outputs.Any());
            Assert.IsTrue(silo.BuiltNode.CanTakeInput(silo.Pair("rocket-fuel")));
        }

        [TestMethod]
        public void Silo_RemovingLastCargo_RestoresPartOutput() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            builder.Link(builder.Supply("plate"), silo);
            GraphBuilder.BuiltData data = builder.Build();
            data.Solve();

            Assert.AreEqual(1, silo.BuiltNode.CargoItems.Count);
            Assert.AreEqual(0, silo.BuiltNode.Outputs.Count());

            data.Graph.DeleteLink(silo.BuiltNode.InputLinks.Single());

            Assert.AreEqual(0, silo.BuiltNode.CargoItems.Count);
            Assert.IsTrue(silo.BuiltNode.Outputs.Contains(silo.Pair("rocket-part")));
            Assert.IsFalse(silo.BuiltNode.IsClean);
        }

        [TestMethod]
        public void Silo_NotLaunchable_Refused() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo().NotSendable("slag").Launchable("plate");
            GraphBuilder.BuiltData data = builder.Build();
            var water = new ItemQualityPair(TestDataCacheHelper.GetOrCreateFluid(data.Cache, new SubgroupPrototype(data.Cache, "§§test:fluids", "z"), "water"), data.Quality);
            ((ItemPrototype)water.Item!).Weight = 1000;
            ((ItemPrototype)water.Item!).SendToOrbitMode = "automated";

            Assert.IsTrue(silo.BuiltNode.CanTakeInput(silo.Pair("plate")));
            Assert.IsFalse(silo.BuiltNode.CanTakeInput(silo.Pair("slag")));
            Assert.IsFalse(silo.BuiltNode.CanTakeInput(water));
        }

        [TestMethod]
        public void Silo_NoLiftFigure_NothingLaunchable() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            GraphBuilder.BuiltData data = builder.Build();
            data.Graph.NetworkFigures = NetworkFigures.None;

            Assert.IsFalse(silo.BuiltNode.CanTakeInput(silo.Pair("plate")));
        }

        [TestMethod]
        public void Silo_ResearchProductivity_ShortensCraft() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo();
            GraphBuilder.BuiltData data = builder.Build();
            Assert.AreEqual(150, silo.BuiltNode.CraftSecondsPerRocket, 1e-9);

            ((RecipeNodeController)silo.BuiltNode.Controller).SetExtraProductivityBonus(0.5);

            Assert.AreEqual(100, silo.BuiltNode.CraftSecondsPerRocket, 1e-9);
            Assert.AreEqual(100, silo.BuiltNode.CycleSeconds, 1e-9);
        }

        [TestMethod]
        public void Silo_LaunchSeconds_TypedOverridesDerivedAndClamps() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo();
            GraphBuilder.BuiltData data = builder.Build();
            var controller = (RocketSiloNodeController)silo.BuiltNode.Controller;
            Assert.AreEqual(40, silo.BuiltNode.LaunchSeconds, 1e-9);

            controller.SetLaunchSeconds(1000);
            Assert.AreEqual(600, silo.BuiltNode.LaunchSeconds, 1e-9);
            Assert.AreEqual(600, silo.BuiltNode.CycleSeconds, 1e-9);

            controller.SetLaunchSeconds(null);
            Assert.AreEqual(40, silo.BuiltNode.LaunchSeconds, 1e-9);
        }

        [TestMethod]
        public void Silo_QualityReplacement_KeepsCargoAndSettings() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            builder.Link(builder.Supply("plate"), silo);
            GraphBuilder.BuiltData data = builder.Build();
            var controller = (RocketSiloNodeController)silo.BuiltNode.Controller;
            controller.SetCargoRate(silo.Pair("plate"), new CargoRate(RateType.Manual, 10));
            controller.SetLaunchSeconds(100);

            var better = new QualityPrototype(data.Cache, "uncommon", "Uncommon", "b");
            NodeReplacement replacement = data.Graph.ReplaceRecipeNodeQuality(silo.BuiltNode, better);

            var copy = (RocketSiloNode)replacement.New;
            Assert.AreEqual(1, copy.CargoItems.Count);
            Assert.AreEqual(new CargoRate(RateType.Manual, 10), copy.RateFor(silo.Pair("plate")));
            Assert.AreEqual(100, copy.TypedLaunchSeconds);
        }
    }
}
