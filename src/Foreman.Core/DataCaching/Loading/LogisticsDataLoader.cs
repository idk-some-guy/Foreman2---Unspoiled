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
        private const double UnlimitedLiftWeight = 281474976710656d;
        private const double DefaultLiftWeight = 1_000_000d;
        private double? _utilityLiftWeight;
        private bool _unlimitedSiloLift;

        public void Load(JsonObject jsonData, Dictionary<string, IconColorPair> iconCache) {
            foreach (JsonNode row in PresetJson.EnumerateArray(jsonData, "logistics"))
                ProcessRow(row, iconCache);
            _store.RocketLiftWeight ??= _utilityLiftWeight ?? (_unlimitedSiloLift ? DefaultLiftWeight : null);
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

            if (_owner.HasNetworkData)
                ProcessNetworkRow(row, type, name, friendlyName, iconCache);
        }

        private static double? FiniteLift(double? lift) => lift is double value && value < UnlimitedLiftWeight ? value : null;

        private void ProcessNetworkRow(JsonNode row, string type, string name, string friendlyName, Dictionary<string, IconColorPair> iconCache) {
            switch (type) {
                case "rocket-silo":
                    if (PresetJson.GetInt32(row, "rocket_parts_required") is int parts && parts > 0) {
                        var silo = new RocketSiloPrototype(_owner, name, friendlyName) {
                            PartsPerRocket = parts,
                            PartsStorageCap = PresetJson.GetInt32(row, "rocket_parts_storage_cap"),
                            FixedRecipe = PresetJson.GetString(row, "fixed_recipe") ?? string.Empty,
                            LiftWeight = FiniteLift(Positive(row, "lift_weight")),
                            DerivedLaunchSeconds = DeriveLaunchSeconds(row),
                        };
                        SetIcon(silo, row, name, iconCache);
                        _store.RocketSilos[name] = silo;
                        if (silo.LiftWeight is not null)
                            _store.RocketLiftWeight ??= silo.LiftWeight;
                        else if (Positive(row, "lift_weight") is not null)
                            _unlimitedSiloLift = true;
                    }
                    break;
                case "logistic-robot":
                case "construction-robot":
                    if (PresetJson.GetDouble(row, "speed") is double speed && speed > 0) {
                        var robot = new RobotPrototype(_owner, name, friendlyName, speed * TicksPerSecond) {
                            Payload = PresetJson.GetInt32(row, "max_payload_size") ?? 1,
                            MaxEnergy = PresetJson.GetDouble(row, "max_energy") ?? 0,
                            EnergyPerTile = PresetJson.GetDouble(row, "energy_per_move") ?? 0,
                            IdleWatts = (PresetJson.GetDouble(row, "energy_per_tick") ?? 0) * TicksPerSecond,
                        };
                        SetIcon(robot, row, name, iconCache);
                        _store.Robots[name] = robot;
                    }
                    break;
                case "roboport":
                    if (PresetJson.GetDouble(row, "charging_watts") is double chargingWatts && chargingWatts > 0) {
                        var roboport = new RoboportPrototype(_owner, name, friendlyName, chargingWatts) {
                            ChargingStations = PresetJson.GetInt32(row, "charging_station_count") ?? 0,
                            LogisticsRadius = PresetJson.GetDouble(row, "logistics_radius") ?? 0,
                        };
                        SetIcon(roboport, row, name, iconCache);
                        _store.Roboports[name] = roboport;
                    }
                    break;
                case "cargo-wagon":
                    if (PresetJson.GetInt32(row, "inventory_size") is int slots && slots > 0) {
                        var wagon = new CargoWagonPrototype(_owner, name, friendlyName, slots);
                        SetIcon(wagon, row, name, iconCache);
                        _store.CargoWagons[name] = wagon;
                    }
                    break;
                case "fluid-wagon":
                    if (PresetJson.GetDouble(row, "capacity") is double capacity && capacity > 0) {
                        var wagon = new FluidWagonPrototype(_owner, name, friendlyName, capacity);
                        SetIcon(wagon, row, name, iconCache);
                        _store.FluidWagons[name] = wagon;
                    }
                    break;
                case "utility-constants":
                    _utilityLiftWeight = FiniteLift(Positive(row, "rocket_lift_weight"));
                    break;
            }
        }

        private static double? Positive(JsonNode row, string property) =>
            PresetJson.GetDouble(row, property) is double value && value > 0 ? value : null;

        private static double? DeriveLaunchSeconds(JsonNode row) {
            double ticks = 0;
            bool any = false;
            void Add(double? term) {
                if (term is double t) {
                    ticks += t;
                    any = true;
                }
            }

            double? blinks = Positive(row, "times_to_blink");
            double? blinkSpeed = Positive(row, "light_blinking_speed");
            Add(blinks is not null && blinkSpeed is not null ? 2 * blinks / blinkSpeed : null);
            Add(2 / Positive(row, "door_opening_speed"));
            Add(Positive(row, "rocket_rising_delay"));
            Add(1 / Positive(row, "rising_speed"));
            Add(Positive(row, "launch_wait_time"));
            Add(1 / Positive(row, "engine_starting_speed"));
            return any ? ticks / TicksPerSecond : null;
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
