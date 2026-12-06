using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace Foreman.Core.Tests.Logistics {
    [TestClass]
    public class LogisticsExportTests {
        private static readonly string[] BeltTypes = ["transport-belt", "underground-belt", "splitter"];
        private static readonly string[] InserterFields = [
            "rotation_speed", "extension_speed", "stack_size_bonus", "bulk",
            "uses_stack_size_bonus", "max_belt_stack_size", "pickup_position", "drop_position"];

        private static JsonNode ReadPreset(string presetName) =>
            JsonNode.Parse(File.ReadAllText(Path.Combine(PresetDataCacheFixture.PresetsDirectory, presetName + ".pjson")))!;

        private static JsonObject[] Rows(string presetName, string type) =>
            [.. ReadPreset(presetName)["logistics"]!.AsArray().Select(r => r!.AsObject()).Where(r => (string)r["type"]! == type)];

        private static JsonObject Row(string presetName, string name) =>
            ReadPreset(presetName)["logistics"]!.AsArray().Select(r => r!.AsObject()).Single(r => (string)r["name"]! == name);

        [TestMethod]
        [DataRow("Factorio 2.0 Vanilla")]
        [DataRow("Factorio 2.0 Space Age")]
        [DataRow("Factorio 2.1 Vanilla")]
        [DataRow("Factorio 2.1 Space Age")]
        public void Preset_IsCurrentExportVersion(string preset) =>
            Assert.AreEqual(3, (int)ReadPreset(preset)["foreman_export_version"]!);

        [TestMethod]
        [DataRow("Factorio 2.0 Vanilla", false)]
        [DataRow("Factorio 2.0 Space Age", true)]
        [DataRow("Factorio 2.1 Vanilla", false)]
        [DataRow("Factorio 2.1 Space Age", true)]
        public void Preset_BeltSpeeds_AreVanillaTiers(string preset, bool spaceAge) {
            Assert.AreEqual(15, (double)Row(preset, "transport-belt")["belt_speed"]! * 480, 1e-6);
            Assert.AreEqual(30, (double)Row(preset, "fast-transport-belt")["belt_speed"]! * 480, 1e-6);
            Assert.AreEqual(45, (double)Row(preset, "express-transport-belt")["belt_speed"]! * 480, 1e-6);
            Assert.AreEqual(spaceAge, Rows(preset, "transport-belt").Any(r => (string)r["name"]! == "turbo-transport-belt"));
            if (spaceAge)
                Assert.AreEqual(60, (double)Row(preset, "turbo-transport-belt")["belt_speed"]! * 480, 1e-6);
        }

        [TestMethod]
        [DataRow("Factorio 2.0 Vanilla")]
        [DataRow("Factorio 2.0 Space Age")]
        [DataRow("Factorio 2.1 Vanilla")]
        [DataRow("Factorio 2.1 Space Age")]
        public void Preset_EveryBeltRowHasBeltSpeed(string preset) {
            foreach (string type in BeltTypes) {
                JsonObject[] rows = Rows(preset, type);
                Assert.IsNotEmpty(rows, type);
                foreach (JsonObject row in rows)
                    Assert.IsNotNull(row["belt_speed"], (string)row["name"]!);
            }
        }

        [TestMethod]
        [DataRow("Factorio 2.0 Vanilla")]
        [DataRow("Factorio 2.0 Space Age")]
        [DataRow("Factorio 2.1 Vanilla")]
        [DataRow("Factorio 2.1 Space Age")]
        public void Preset_EveryInserterHasEveryField(string preset) {
            JsonObject[] inserters = Rows(preset, "inserter");
            Assert.IsNotEmpty(inserters);
            foreach (JsonObject row in inserters)
                foreach (string field in InserterFields)
                    Assert.IsNotNull(row[field], (string)row["name"]! + "." + field);
            Assert.AreEqual(0.014, (double)Row(preset, "inserter")["rotation_speed"]!, 1e-6);
            Assert.AreEqual(0.04, (double)Row(preset, "fast-inserter")["rotation_speed"]!, 1e-6);
            Assert.AreEqual(0.02, (double)Row(preset, "long-handed-inserter")["rotation_speed"]!, 1e-6);
            Assert.IsTrue((bool)Row(preset, "bulk-inserter")["bulk"]!);
        }

        [TestMethod]
        [DataRow("Factorio 2.0 Vanilla")]
        [DataRow("Factorio 2.0 Space Age")]
        [DataRow("Factorio 2.1 Vanilla")]
        [DataRow("Factorio 2.1 Space Age")]
        public void Preset_PumpRate(string preset) =>
            Assert.AreEqual(1200, (double)Row(preset, "pump")["pumping_speed"]! * 60, 1e-6);

        [TestMethod]
        [DataRow("Factorio 2.0 Vanilla")]
        [DataRow("Factorio 2.0 Space Age")]
        [DataRow("Factorio 2.1 Vanilla")]
        [DataRow("Factorio 2.1 Space Age")]
        public void Preset_GlobalNodeFigures(string preset) {
            Assert.IsGreaterThan(0, (double)Row(preset, "cargo-wagon")["inventory_size"]!);
            Assert.IsGreaterThan(0, (double)Row(preset, "fluid-wagon")["capacity"]!);
            Assert.IsGreaterThanOrEqualTo(1, (double)Row(preset, "logistic-robot")["max_payload_size"]!);
        }
    }
}
