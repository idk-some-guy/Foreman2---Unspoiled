using Foreman;
using Foreman.DataCaching;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Foreman.Core.Tests.Logistics {
    [TestClass]
    public class LogisticsDataCacheTests {
        private const string PyanodonPreset = "Factorio 2.0 Pyanodon";

        [TestMethod]
        public async Task Load_Vanilla21_HasBeltsInsertersPumps() {
            DataCache dc = await PresetDataCacheFixture.GetLoadedAsync(PresetDataCacheFixture.Vanilla21);

            Assert.AreEqual(15, dc.Belts["transport-belt"].ItemsPerSecond, 1e-6);
            Assert.IsFalse(dc.Belts.ContainsKey("underground-belt"));
            Assert.IsFalse(dc.Belts.ContainsKey("splitter"));
            Assert.AreEqual(0.04, dc.Inserters["fast-inserter"].RotationSpeed, 1e-9);
            Assert.AreEqual(1200, dc.Pumps["pump"].UnitsPerSecond, 1e-6);
            Assert.IsFalse(dc.Pumps.ContainsKey("offshore-pump"));
            Assert.IsTrue(dc.HasLogisticsData);
        }

        [TestMethod]
        public async Task Load_Vanilla21_InserterFieldsAreRead() {
            DataCache dc = await PresetDataCacheFixture.GetLoadedAsync(PresetDataCacheFixture.Vanilla21);

            var fast = dc.Inserters["fast-inserter"];
            Assert.AreEqual(0.1, fast.ExtensionSpeed, 1e-9);
            Assert.AreEqual(1, fast.PickupDistance, 1e-9);
            Assert.AreEqual(1.2, fast.DropDistance, 1e-9);
            Assert.IsTrue(fast.UsesStackSizeBonus);
            Assert.IsFalse(fast.Bulk);
            Assert.IsTrue(dc.Inserters["bulk-inserter"].Bulk);
        }

        [TestMethod]
        public async Task Load_BeltFriendlyName_MatchesItem() {
            DataCache dc = await PresetDataCacheFixture.GetLoadedAsync(PresetDataCacheFixture.Vanilla21);

            Assert.AreEqual(dc.Items["transport-belt"].FriendlyName, dc.Belts["transport-belt"].FriendlyName);
        }

        [TestMethod]
        public async Task Load_EntityIconsResolve() {
            var dc = new DataCache(false);
            await dc.LoadAllData(new Preset(PresetDataCacheFixture.Vanilla21, true, true), NullProgress.Instance, loadIcons: true);

            Assert.AreNotSame(DataCache.UnknownIcon, dc.Belts["transport-belt"].Icon);
            Assert.AreNotSame(DataCache.UnknownIcon, dc.Inserters["fast-inserter"].Icon);
            Assert.AreNotSame(DataCache.UnknownIcon, dc.Pumps["pump"].Icon);
        }

        [TestMethod]
        public async Task Load_EntityWithZeroSpeed_IsSkipped() {
            DataCache dc = await LoadInlineAsync(2, new JsonArray(
                Row("dead-belt", "transport-belt", ("belt_speed", 0)),
                Row("speedless-belt", "transport-belt"),
                Row("dead-inserter", "inserter", ("extension_speed", 0.1)),
                Row("dead-pump", "pump"),
                Row("underground-belt", "underground-belt", ("belt_speed", 0.03125)),
                Row("cargo-wagon", "cargo-wagon"),
                Row("mystery", "teleporter", ("belt_speed", 1)),
                JsonValue.Create(1)));

            Assert.IsEmpty(dc.Belts);
            Assert.IsEmpty(dc.Inserters);
            Assert.IsEmpty(dc.Pumps);
        }

        [TestMethod]
        public async Task Load_Version2Row_LoadsWithDefensiveDefaults() {
            DataCache dc = await LoadInlineAsync(2, new JsonArray(
                Row("slow-inserter", "inserter", ("rotation_speed", 0.01)),
                Row("belt", "transport-belt", ("belt_speed", 0.0625)),
                Row("pump", "pump", ("pumping_speed", 10))));

            Assert.AreEqual(30, dc.Belts["belt"].ItemsPerSecond, 1e-9);
            Assert.AreEqual(600, dc.Pumps["pump"].UnitsPerSecond, 1e-9);
            Assert.AreEqual(1, dc.Inserters["slow-inserter"].MaxBeltStackSize);
            Assert.AreEqual(0, dc.Inserters["slow-inserter"].PickupDistance);
        }

        [TestMethod]
        public async Task Load_Version1Preset_HasNoLogisticsData() {
            var dc = new DataCache(false);
            await dc.LoadAllData(new Preset(PyanodonPreset, true, true), NullProgress.Instance, loadIcons: false);

            Assert.IsEmpty(dc.Belts);
            Assert.IsEmpty(dc.Inserters);
            Assert.IsEmpty(dc.Pumps);
            Assert.AreEqual(0, dc.Version);
            Assert.IsFalse(dc.HasLogisticsData);
            Assert.IsTrue(PresetExportFormat.IsOutdated(dc));
        }

        [TestMethod]
        public async Task Load_ExplicitVersion1PresetWithLogisticsRows_IgnoresThemAndIsOutdated() {
            DataCache dc = await LoadInlineAsync(1, [Row("transport-belt", "transport-belt", ("belt_speed", 0.03125))]);

            Assert.AreEqual(1, dc.Version);
            Assert.IsEmpty(dc.Belts);
            Assert.IsFalse(dc.HasLogisticsData);
            Assert.IsTrue(PresetExportFormat.IsOutdated(dc));
        }

        [TestMethod]
        public async Task CurrentVersion_Is3() {
            int current = PresetExportFormat.CurrentVersion;
            Assert.AreEqual(3, current);
            DataCache dc = await PresetDataCacheFixture.GetLoadedAsync(PresetDataCacheFixture.Vanilla21);
            Assert.IsFalse(PresetExportFormat.IsOutdated(dc));
        }

        private static JsonObject Row(string name, string type, params (string Key, double Value)[] fields) {
            var row = new JsonObject { ["name"] = name, ["type"] = type };
            foreach ((string key, double value) in fields)
                row[key] = value;
            return row;
        }

        private static async Task<DataCache> LoadInlineAsync(int version, JsonArray logistics) {
            string dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(dir);
            try {
                var preset = new JsonObject {
                    ["foreman_export_version"] = version,
                    ["mods"] = new JsonArray(new JsonObject { ["name"] = "base", ["version"] = "2.1.24" }),
                    ["logistics"] = logistics,
                };
                File.WriteAllText(Path.Combine(dir, "Logistics Preset.pjson"), preset.ToJsonString());

                var cache = new DataCache(filterRecipes: false);
                await cache.LoadAllData(new Preset("Logistics Preset", true, true), NullProgress.Instance, loadIcons: false, userPresetsDirectoryOverride: dir);
                return cache;
            } finally {
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}
