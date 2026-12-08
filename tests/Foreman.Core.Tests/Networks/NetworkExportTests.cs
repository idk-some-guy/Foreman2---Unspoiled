using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace Foreman.Core.Tests.Networks {
    [TestClass]
    public class NetworkExportTests {
        private static readonly string[] OrbitModes = ["not-sendable", "manual", "automated"];

        private static JsonNode ReadPreset(string presetName) =>
            JsonNode.Parse(File.ReadAllText(Path.Combine(PresetDataCacheFixture.PresetsDirectory, presetName + ".pjson")))!;

        private static JsonObject Row(string presetName, string name) =>
            ReadPreset(presetName)["logistics"]!.AsArray().Select(r => r!.AsObject()).Single(r => (string)r["name"]! == name);

        [TestMethod]
        [DataRow("Factorio 2.0 Vanilla")]
        [DataRow("Factorio 2.0 Space Age")]
        [DataRow("Factorio 2.1 Vanilla")]
        [DataRow("Factorio 2.1 Space Age")]
        public void Preset_IsExportVersion3(string preset) =>
            Assert.AreEqual(3, (int)ReadPreset(preset)["foreman_export_version"]!);

        [TestMethod]
        [DataRow("Factorio 2.0 Vanilla", 100)]
        [DataRow("Factorio 2.0 Space Age", 50)]
        [DataRow("Factorio 2.1 Vanilla", 100)]
        [DataRow("Factorio 2.1 Space Age", 50)]
        public void Preset_RocketSilo(string preset, int partsRequired) {
            JsonObject silo = Row(preset, "rocket-silo");
            Assert.AreEqual(partsRequired, (int)silo["rocket_parts_required"]!);
            Assert.AreEqual("rocket-part", (string)silo["fixed_recipe"]!);
            Assert.IsGreaterThan(0, (double)silo["rocket_rising_delay"]!);
            Assert.IsGreaterThan(0, (double)silo["door_opening_speed"]!);
        }

        [TestMethod]
        [DataRow("Factorio 2.0 Vanilla")]
        [DataRow("Factorio 2.0 Space Age")]
        public void Preset_LiftWeight_TwoZero_IsUtilityConstant(string preset) {
            JsonObject constants = Row(preset, "utility-constants");
            Assert.AreEqual("utility-constants", (string)constants["type"]!);
            Assert.AreEqual(1000000, (double)constants["rocket_lift_weight"]!, 0);
        }

        [TestMethod]
        [DataRow("Factorio 2.1 Vanilla", false)]
        [DataRow("Factorio 2.1 Space Age", true)]
        public void Preset_LiftWeight_TwoOne_IsOnTheSilo(string preset, bool spaceAge) {
            JsonObject silo = Row(preset, "rocket-silo");
            Assert.IsGreaterThan(0, (double)silo["lift_weight"]!);
            if (spaceAge)
                Assert.AreEqual(1000000, (double)silo["lift_weight"]!, 0);
        }

        [TestMethod]
        [DataRow("Factorio 2.0 Vanilla")]
        [DataRow("Factorio 2.0 Space Age")]
        [DataRow("Factorio 2.1 Vanilla")]
        [DataRow("Factorio 2.1 Space Age")]
        public void Preset_CargoWagon(string preset) {
            Assert.AreEqual(40, (int)Row(preset, "cargo-wagon")["inventory_size"]!);
            Assert.IsGreaterThan(0, (double)Row(preset, "fluid-wagon")["capacity"]!);
        }

        [TestMethod]
        [DataRow("Factorio 2.0 Vanilla")]
        [DataRow("Factorio 2.0 Space Age")]
        [DataRow("Factorio 2.1 Vanilla")]
        [DataRow("Factorio 2.1 Space Age")]
        public void Preset_Roboport(string preset) {
            JsonObject roboport = Row(preset, "roboport");
            Assert.AreEqual(500000, (double)roboport["charging_watts"]!);
            Assert.AreEqual(4, (double)roboport["charging_station_count"]!);
            Assert.IsGreaterThan(0, (double)roboport["logistics_radius"]!);
        }

        [TestMethod]
        [DataRow("Factorio 2.0 Vanilla")]
        [DataRow("Factorio 2.0 Space Age")]
        [DataRow("Factorio 2.1 Vanilla")]
        [DataRow("Factorio 2.1 Space Age")]
        public void Preset_RobotEnergy(string preset) {
            JsonObject robot = Row(preset, "logistic-robot");
            Assert.IsGreaterThan(0, (double)robot["max_energy"]!);
            Assert.IsGreaterThan(0, (double)robot["energy_per_move"]!);
            Assert.IsGreaterThanOrEqualTo(0, (double)robot["energy_per_tick"]!);
        }

        [TestMethod]
        [DataRow("Factorio 2.0 Vanilla")]
        [DataRow("Factorio 2.0 Space Age")]
        [DataRow("Factorio 2.1 Vanilla")]
        [DataRow("Factorio 2.1 Space Age")]
        public void Preset_SendToOrbitMode(string preset) {
            JsonObject[] items = [.. ReadPreset(preset)["items"]!.AsArray().Select(r => r!.AsObject())];
            foreach (JsonObject item in items)
                CollectionAssert.Contains(OrbitModes, (string?)item["send_to_orbit_mode"], (string)item["name"]!);
            Assert.IsTrue(items.Any(i => (string)i["send_to_orbit_mode"]! != "not-sendable"));
        }
    }
}
