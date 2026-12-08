using Foreman;
using Foreman.DataCaching;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.Models.Research;
using Foreman.Serialization;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;

namespace Foreman.Core.Tests.Research {
    [TestClass]
    public class RocketPartProductivityTests : ForemanTestBase {
        private static readonly DateTime SyncedAt = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private static GraphBuilder.SiloBuilder BuildSilo(out GraphBuilder.BuiltData data) {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo();
            data = builder.Build();
            TestDataCacheHelper.RequireStore(data.Cache).RocketSilos[silo.Silo.Name] = silo.Silo;
            return silo;
        }

        [TestMethod]
        public void FromSave_RocketPartRecipe_LandsInFieldOnly() {
            var info = new SaveFileInfo();
            info.RecipeProductivity["rocket-part"] = 0.3;
            info.RecipeProductivity["steel-plate"] = 0.1;

            ResearchState state = ResearchStateMapper.FromSave(info, "/tmp/x/saves/Megabase.zip", SyncedAt);

            Assert.AreEqual(0.3, state.RocketPartProductivity);
            Assert.AreEqual(0.3, state.GetSynced(ResearchField.RocketPartProductivity));
            Assert.IsFalse(state.RecipeProductivity.ContainsKey("rocket-part"));
            Assert.IsFalse(state.SyncedRecipeProductivity.ContainsKey("rocket-part"));
            Assert.AreEqual(0.1, state.RecipeProductivity["steel-plate"]);
            Assert.AreEqual(0, state.HandEditCount);
        }

        [TestMethod]
        public void FromSave_CacheWithSilo_UsesItsFixedRecipe() {
            BuildSilo(out GraphBuilder.BuiltData data);
            TestDataCacheHelper.RequireStore(data.Cache).RocketSilos["other-silo"] = TestPrototypeFactory.Silo("other-silo", "other-part");
            var info = new SaveFileInfo();
            info.RecipeProductivity["other-part"] = 0.2;

            ResearchState state = ResearchStateMapper.FromSave(info, "/tmp/x/saves/Megabase.zip", SyncedAt, data.Cache);

            Assert.AreEqual(0.2, state.RocketPartProductivity);
            Assert.AreEqual(0, state.RecipeProductivity.Count);
        }

        [TestMethod]
        public async System.Threading.Tasks.Task ReadAsync_CacheWithModdedSilo_MapsItsRecipeToTheField() {
            BuildSilo(out GraphBuilder.BuiltData data);
            TestDataCacheHelper.RequireStore(data.Cache).RocketSilos["other-silo"] = TestPrototypeFactory.Silo("other-silo", "other-part");
            var info = new SaveFileInfo();
            info.RecipeProductivity["other-part"] = 0.2;
            var result = new SaveFileReader.Result { Outcome = SaveFileLoadOutcome.Ok, SaveFileInfo = info };

            ResearchRead read = await ResearchSync.ReadAsync("/tmp/x/saves/Megabase.zip", System.Threading.CancellationToken.None, (_, _) => result, null, data.Cache);

            Assert.AreEqual(0.2, read.State!.RocketPartProductivity);
        }

        [TestMethod]
        public void OldGraph_RecipeEntry_MovesToField() {
            GraphBuilder.SiloBuilder silo = BuildSilo(out GraphBuilder.BuiltData data);
            data.Graph.Research = ResearchState.None.WithRecipe("rocket-part", 0.2).WithRecipe("steel-plate", 0.1);
            string json = GraphSaveCodec.WriteProductionGraphToString(data.Graph, writeIndented: false);
            ProductionGraphSaveDocument document = GraphSaveCodec.ReadGraphPayload(json)!;

            ProductionGraph loaded = new();
            GraphSaveLoader.LoadProductionGraph(loaded, data.Cache, document, applySolverSettings: true, applyResearch: true);

            Assert.AreEqual(0.2, loaded.Research.RocketPartProductivity);
            Assert.IsFalse(loaded.Research.RecipeProductivity.ContainsKey("rocket-part"));
            Assert.AreEqual(0.1, loaded.Research.RecipeProductivity["steel-plate"]);
            Assert.IsNotNull(silo.BuiltNode);
        }

        [TestMethod]
        public void OldGraph_FieldPresent_KeepsFieldOverStrayEntry() {
            BuildSilo(out GraphBuilder.BuiltData data);
            data.Graph.Research = ResearchState.None.WithRecipe("rocket-part", 0.2).WithValue(ResearchField.RocketPartProductivity, 0.4);
            string json = GraphSaveCodec.WriteProductionGraphToString(data.Graph, writeIndented: false);

            ProductionGraph loaded = new();
            GraphSaveLoader.LoadProductionGraph(loaded, data.Cache, GraphSaveCodec.ReadGraphPayload(json)!, applySolverSettings: true, applyResearch: true);

            Assert.AreEqual(0.4, loaded.Research.RocketPartProductivity);
            Assert.IsFalse(loaded.Research.RecipeProductivity.ContainsKey("rocket-part"));
        }

        [TestMethod]
        public void RecipeNode_RocketPart_UsesField() {
            GraphBuilder.SiloBuilder silo = BuildSilo(out GraphBuilder.BuiltData data);
            RecipeNode node = silo.BuiltNode;
            data.Graph.Research = ResearchState.None.WithRecipe("rocket-part", 0.9).WithValue(ResearchField.RocketPartProductivity, 0.5);

            Assert.AreEqual(0.5, node.GetProductivityBonus(), 1e-12);
            Assert.AreEqual(0.5, node.ResearchProductivityBonus, 1e-12);
        }

        [TestMethod]
        public void RecipeNode_RocketPart_StrayEntryIgnored() {
            GraphBuilder.SiloBuilder silo = BuildSilo(out GraphBuilder.BuiltData data);
            data.Graph.Research = ResearchState.None.WithRecipe("rocket-part", 0.9);

            Assert.AreEqual(0, silo.BuiltNode.GetProductivityBonus(), 1e-12);
        }

        [TestMethod]
        public void Silo_CraftSeconds_FollowField() {
            GraphBuilder.SiloBuilder silo = BuildSilo(out GraphBuilder.BuiltData data);
            Assert.AreEqual(150, silo.BuiltNode.CraftSecondsPerRocket, 1e-9);

            data.Graph.Research = ResearchState.None.WithValue(ResearchField.RocketPartProductivity, 0.5);

            Assert.AreEqual(100, silo.BuiltNode.CraftSecondsPerRocket, 1e-9);
        }

        [TestMethod]
        public void ResearchChange_Field_Resolves() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            foreach (string name in new[] { "rocket-fuel", "low-density-structure", "processing-unit", "plate" })
                builder.Link(builder.Supply(name), silo);
            GraphBuilder.BuiltData data = builder.Build();
            TestDataCacheHelper.RequireStore(data.Cache).RocketSilos[silo.Silo.Name] = silo.Silo;
            ((RocketSiloNodeController)silo.BuiltNode.Controller).SetCargoRate(silo.Pair("plate"), new CargoRate(RateType.Manual, 10));
            data.Solve();
            int solves = 0;
            data.Graph.SolveEnded += (_, _) => solves++;

            data.Graph.Research = data.Graph.Research.WithValue(ResearchField.RocketPartProductivity, 0.5);

            Assert.AreEqual(1, solves);
            Assert.AreEqual(100, silo.BuiltNode.CraftSecondsPerRocket, 1e-9);
        }
    }
}
