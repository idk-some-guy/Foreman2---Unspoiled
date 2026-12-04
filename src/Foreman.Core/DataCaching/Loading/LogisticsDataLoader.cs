using Foreman.DataCaching.DataTypes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace Foreman.DataCaching.Loading {
    internal sealed class LogisticsDataLoader(DataCache owner, DataCacheStore store) {
        private const double BeltSpeedToItemsPerSecond = 480;
        private const double TicksPerSecond = 60;

        private readonly DataCache _owner = owner;
        private readonly DataCacheStore _store = store;

        public void Load(JsonObject jsonData, Dictionary<string, IconColorPair> iconCache) {
            foreach (JsonNode row in PresetJson.EnumerateArray(jsonData, "logistics"))
                ProcessRow(row, iconCache);
        }

        private void ProcessRow(JsonNode row, Dictionary<string, IconColorPair> iconCache) {
            if (row is not JsonObject)
                return;
            if (PresetJson.GetString(row, "type") is not string type || PresetJson.GetString(row, "name") is not string name)
                return;
            string friendlyName = _store.Items.TryGetValue(name, out IItem? item) ? item.FriendlyName : name;

            switch (type) {
                case "transport-belt":
                    if (PresetJson.GetDouble(row, "belt_speed") is double beltSpeed && beltSpeed > 0) {
                        var belt = new BeltPrototype(_owner, name, friendlyName, beltSpeed * BeltSpeedToItemsPerSecond);
                        SetIcon(belt, row, name, iconCache);
                        _store.Belts[name] = belt;
                    }
                    break;
                case "pump":
                    if (PresetJson.GetDouble(row, "pumping_speed") is double pumpSpeed && pumpSpeed > 0) {
                        var pump = new PumpPrototype(_owner, name, friendlyName, pumpSpeed * TicksPerSecond);
                        SetIcon(pump, row, name, iconCache);
                        _store.Pumps[name] = pump;
                    }
                    break;
                case "inserter":
                    if (PresetJson.GetDouble(row, "rotation_speed") is double rotation && rotation > 0) {
                        var inserter = new InserterPrototype(_owner, name, friendlyName) {
                            RotationSpeed = rotation,
                            ExtensionSpeed = PresetJson.GetDouble(row, "extension_speed") ?? 0,
                            StackSizeBonus = PresetJson.GetInt32(row, "stack_size_bonus") ?? 0,
                            Bulk = PresetJson.GetBool(row, "bulk") ?? false,
                            UsesStackSizeBonus = PresetJson.GetBool(row, "uses_stack_size_bonus") ?? true,
                            MaxBeltStackSize = PresetJson.GetInt32(row, "max_belt_stack_size") ?? 1,
                            PickupDistance = VectorLength(row, "pickup_position"),
                            DropDistance = VectorLength(row, "drop_position"),
                        };
                        SetIcon(inserter, row, name, iconCache);
                        _store.Inserters[name] = inserter;
                    }
                    break;
            }
        }

        private static double VectorLength(JsonNode row, string property) {
            double[] parts = [.. PresetJson.EnumerateArray(row, property).Select(n => PresetJson.GetDoubleValue(n) ?? 0)];
            return parts.Length == 2 ? Math.Sqrt((parts[0] * parts[0]) + (parts[1] * parts[1])) : 0;
        }

        private static void SetIcon(DataObjectBasePrototype target, JsonNode row, string name, Dictionary<string, IconColorPair> iconCache) {
            string?[] keys = [
                PresetJson.GetString(row, "icon_name"),
                PresetJson.GetString(row, "icon_alt_name"),
                "icon.e." + name,
                "icon.i." + name,
            ];
            foreach (string? key in keys)
                if (key is not null && iconCache.TryGetValue(key, out var icp)) {
                    target.SetIconAndColor(icp);
                    return;
                }
        }
    }
}
