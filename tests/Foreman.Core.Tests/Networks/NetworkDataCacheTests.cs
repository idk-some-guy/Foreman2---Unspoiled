using Foreman;
using Foreman.DataCaching;
using Foreman.Models.Networks;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Foreman.Core.Tests.Networks {
    [TestClass]
    public class NetworkDataCacheTests {
        [TestMethod]
        public async Task Load_Vanilla21_HasNetworkFigures() {
            DataCache dc = await PresetDataCacheFixture.GetLoadedAsync(PresetDataCacheFixture.Vanilla21);

            Assert.AreEqual(100, dc.RocketSilos["rocket-silo"].PartsPerRocket);
            Assert.AreEqual("rocket-part", dc.RocketSilos["rocket-silo"].FixedRecipe);
            Assert.AreEqual(1000000d, dc.RocketLiftWeight);
            Assert.AreEqual(40, dc.CargoWagon!.Slots);
            Assert.IsGreaterThan(0, dc.LogisticRobot!.SpeedTilesPerSecond);
            Assert.IsGreaterThanOrEqualTo(1, dc.Roboport!.ChargingStations);
            Assert.IsTrue(dc.HasNetworkData);
        }

        [TestMethod]
        [DataRow("Factorio 2.0 Vanilla")]
        [DataRow("Factorio 2.1 Vanilla")]
        public async Task Load_BundledVanilla_SatelliteIsOnePerRocket(string preset) {
            DataCache dc = await PresetDataCacheFixture.GetLoadedAsync(preset);

            Assert.AreEqual(1, SiloMath.ItemsPerRocket(dc.RocketLiftWeight!.Value, dc.Items["satellite"].Weight));
        }

        [TestMethod]
        public async Task Load_SpaceAge21_SiloNeedsFiftyPartsAndHasLiftWeight() {
            DataCache dc = await PresetDataCacheFixture.GetLoadedAsync(PresetDataCacheFixture.SpaceAge21);

            Assert.AreEqual(50, dc.RocketSilos["rocket-silo"].PartsPerRocket);
            Assert.AreEqual(1000000d, dc.RocketLiftWeight);
        }

        [TestMethod]
        public async Task Load_SiloFor_FindsFixedRecipe() {
            DataCache dc = await PresetDataCacheFixture.GetLoadedAsync(PresetDataCacheFixture.Vanilla21);

            Assert.AreSame(dc.RocketSilos["rocket-silo"], dc.SiloFor(dc.Recipes["rocket-part"]));
            Assert.IsNull(dc.SiloFor(dc.Recipes["iron-plate"]));
        }

        [TestMethod]
        public async Task Load_DerivedLaunchSeconds_FromFields() {
            DataCache dc = await LoadInlineAsync(3, new JsonArray(
                Row("silo", "rocket-silo", ("rocket_parts_required", 100), ("door_opening_speed", 0.1), ("times_to_blink", 3), ("light_blinking_speed", 0.05),
                    ("rocket_rising_delay", 30), ("rising_speed", 0.01), ("launch_wait_time", 120), ("engine_starting_speed", 0.02)),
                Row("bare-silo", "rocket-silo", ("rocket_parts_required", 100))));

            Assert.AreEqual((120 + 20 + 30 + 100 + 120 + 50) / 60d, dc.RocketSilos["silo"].DerivedLaunchSeconds!.Value, 1e-6);
            Assert.IsNull(dc.RocketSilos["bare-silo"].DerivedLaunchSeconds);
        }

        [TestMethod]
        public async Task Load_SiloFields_AreRead() {
            DataCache dc = await LoadInlineAsync(3, new JsonArray(
                Row("silo", "rocket-silo", ("rocket_parts_required", 50), ("rocket_parts_storage_cap", 50), ("lift_weight", 1000000)),
                Row("big-silo", "rocket-silo", ("rocket_parts_required", 50), ("rocket_parts_storage_cap", 100))));

            Assert.AreEqual(50, dc.RocketSilos["silo"].PartsStorageCap);
            Assert.IsFalse(dc.RocketSilos["silo"].CraftsDuringLaunch);
            Assert.IsTrue(dc.RocketSilos["big-silo"].CraftsDuringLaunch);
            Assert.AreEqual(1000000d, dc.RocketLiftWeight);
        }

        [TestMethod]
        public async Task Load_UtilityConstants_SuppliesLiftWeightWhenNoSiloDoes() {
            DataCache dc = await LoadInlineAsync(3, new JsonArray(
                Row("silo", "rocket-silo", ("rocket_parts_required", 100)),
                Row("utility-constants", "utility-constants", ("rocket_lift_weight", 1000000))));

            Assert.AreEqual(1000000d, dc.RocketLiftWeight);
            Assert.IsTrue(dc.RocketSilos["silo"].CraftsDuringLaunch);
        }

        [TestMethod]
        public async Task Load_RobotAndRoboportAndWagonFields_AreConverted() {
            DataCache dc = await LoadInlineAsync(3, new JsonArray(
                Row("logistic-robot", "logistic-robot", ("speed", 0.05), ("max_payload_size", 2), ("max_energy", 1500000), ("energy_per_move", 5000), ("energy_per_tick", 50)),
                Row("roboport", "roboport", ("charging_watts", 500000), ("charging_station_count", 4), ("logistics_radius", 25)),
                Row("cargo-wagon", "cargo-wagon", ("inventory_size", 40)),
                Row("fluid-wagon", "fluid-wagon", ("capacity", 50000))));

            Assert.AreEqual(3, dc.LogisticRobot!.SpeedTilesPerSecond, 1e-9);
            Assert.AreEqual(2, dc.LogisticRobot.Payload);
            Assert.AreEqual(1500000, dc.LogisticRobot.MaxEnergy);
            Assert.AreEqual(5000, dc.LogisticRobot.EnergyPerTile);
            Assert.AreEqual(3000, dc.LogisticRobot.IdleWatts, 1e-9);
            Assert.AreEqual(500000, dc.Roboport!.ChargingWatts);
            Assert.AreEqual(4, dc.Roboport.ChargingStations);
            Assert.AreEqual(25, dc.Roboport.LogisticsRadius);
            Assert.AreEqual(40, dc.CargoWagon!.Slots);
            Assert.AreEqual(50000, dc.FluidWagon!.Capacity);
        }

        [TestMethod]
        public async Task Load_ItemLaunchable() {
            DataCache dc = await PresetDataCacheFixture.GetLoadedAsync(PresetDataCacheFixture.Vanilla21);

            Assert.IsTrue(dc.Items.Values.Any(i => i.IsLaunchable));
            Assert.IsFalse(dc.Items["iron-plate"].IsLaunchable);
            Assert.AreEqual("not-sendable", dc.Items["iron-plate"].SendToOrbitMode);
        }

        [TestMethod]
        public async Task Load_Version2Preset_HasNoNetworkData() {
            string text = File.ReadAllText(Path.Combine(PresetDataCacheFixture.PresetsDirectory, PresetDataCacheFixture.Vanilla21 + ".pjson"));
            JsonObject preset = JsonNode.Parse(text)!.AsObject();
            preset["foreman_export_version"] = 2;
            JsonArray logistics = preset["logistics"]!.AsArray();
            foreach (JsonNode? row in logistics.Where(r => r!["type"]!.GetValue<string>() is "rocket-silo" or "roboport" or "utility-constants").ToList())
                logistics.Remove(row);
            foreach (JsonNode? item in preset["items"]!.AsArray())
                item!.AsObject().Remove("send_to_orbit_mode");

            DataCache dc = await LoadPresetAsync(preset);

            Assert.IsEmpty(dc.RocketSilos);
            Assert.IsNull(dc.RocketLiftWeight);
            Assert.IsFalse(dc.HasNetworkData);
            Assert.IsTrue(PresetExportFormat.IsOutdated(dc));
            Assert.IsFalse(dc.Items.Values.Any(i => i.IsLaunchable));
        }

        [TestMethod]
        public async Task Load_Version2WithNetworkRows_IgnoresThem() {
            DataCache dc = await LoadInlineAsync(2, new JsonArray(
                Row("silo", "rocket-silo", ("rocket_parts_required", 100), ("lift_weight", 1000000)),
                Row("roboport", "roboport", ("charging_watts", 500000), ("charging_station_count", 4), ("logistics_radius", 25)),
                Row("utility-constants", "utility-constants", ("rocket_lift_weight", 1000000))));

            Assert.IsEmpty(dc.RocketSilos);
            Assert.IsEmpty(dc.Roboports);
            Assert.IsNull(dc.RocketLiftWeight);
        }

        [TestMethod]
        public async Task Load_DerivedLaunchSeconds_WithoutBlinkFields_SumsTheRest() {
            DataCache dc = await LoadInlineAsync(3, [
                Row("silo", "rocket-silo", ("rocket_parts_required", 100), ("door_opening_speed", 0.1), ("rocket_rising_delay", 30),
                    ("rising_speed", 0.01), ("launch_wait_time", 120), ("engine_starting_speed", 0.02))]);

            Assert.AreEqual((20 + 30 + 100 + 120 + 50) / 60d, dc.RocketSilos["silo"].DerivedLaunchSeconds!.Value, 1e-6);
        }

        [TestMethod]
        public async Task Load_SiloLiftWeight_WinsOverUtilityConstants() {
            DataCache dc = await LoadInlineAsync(3, new JsonArray(
                Row("silo", "rocket-silo", ("rocket_parts_required", 100), ("lift_weight", 500000)),
                Row("utility-constants", "utility-constants", ("rocket_lift_weight", 1000000))));

            Assert.AreEqual(500000d, dc.RocketLiftWeight);
        }

        [TestMethod]
        public async Task Load_RowWithZeroFigures_IsSkipped() {
            DataCache dc = await LoadInlineAsync(3, new JsonArray(
                Row("silo", "rocket-silo", ("rocket_parts_required", 0)),
                Row("robot", "logistic-robot", ("speed", 0)),
                Row("roboport", "roboport", ("charging_watts", 0))));

            Assert.IsEmpty(dc.RocketSilos);
            Assert.IsEmpty(dc.Robots);
            Assert.IsEmpty(dc.Roboports);
        }

        private static JsonObject Row(string name, string type, params (string Key, double Value)[] fields) {
            var row = new JsonObject { ["name"] = name, ["type"] = type };
            foreach ((string key, double value) in fields)
                row[key] = value;
            if (type == "rocket-silo")
                row["fixed_recipe"] = "rocket-part";
            return row;
        }

        private static Task<DataCache> LoadInlineAsync(int version, JsonArray logistics) =>
            LoadPresetAsync(new JsonObject {
                ["foreman_export_version"] = version,
                ["mods"] = new JsonArray(new JsonObject { ["name"] = "base", ["version"] = "2.1.24" }),
                ["logistics"] = logistics,
            });

        private static async Task<DataCache> LoadPresetAsync(JsonObject preset) {
            string dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(dir);
            try {
                File.WriteAllText(Path.Combine(dir, "Network Preset.pjson"), preset.ToJsonString());

                var cache = new DataCache(filterRecipes: false);
                await cache.LoadAllData(new Preset("Network Preset", true, true), NullProgress.Instance, loadIcons: false, userPresetsDirectoryOverride: dir);
                return cache;
            } finally {
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}
