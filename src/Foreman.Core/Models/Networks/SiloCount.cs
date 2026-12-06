using Foreman.Models.Nodes;
using System.Collections.Generic;

namespace Foreman.Models.Networks {
    public sealed record SiloCount(RocketSiloNode Node, bool HasData, double RocketsPerMinute, double WantedRocketsPerMinute, double CraftSeconds, double LaunchSeconds,
        bool LaunchTyped, double CycleSeconds, bool Overlaps, double SilosWorth, int Silos, int? FixedSilos, bool IsOverConstrained, int OverBy,
        IReadOnlyList<CargoCount> Cargo);
}
