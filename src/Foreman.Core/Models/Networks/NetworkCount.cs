namespace Foreman.Models.Networks {
    public sealed record NetworkCount(Network Network, bool HasData, bool Stale, bool NeverSolved, double WagonLoadsPerMinute, int? Trains, int? CargoTrains, int? FluidTrains,
        double? CapacityLoadsPerMinute, double? FlightSeconds, double? ChargeSeconds, double? SpeedTilesPerSecond, int? RobotCargo,
        double? EnergyPerTrip, int? Robots, int? Roboports, double MovedPerSec, double? CapacityPerSec,
        bool IsOverConstrained, int OverBy, double StackCount, double FluidCapacity);
}
