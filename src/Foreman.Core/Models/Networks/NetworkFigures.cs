using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;

namespace Foreman.Models.Networks {
    public sealed record NetworkFigures(ICargoWagon? CargoWagon, IFluidWagon? FluidWagon, IRobot? Robot, IRoboport? Roboport, double? RocketLiftWeight, bool HasData) {
        public static NetworkFigures None { get; } = new(null, null, null, null, null, false);

        public static NetworkFigures From(DataCache cache) =>
            new(cache.CargoWagon, cache.FluidWagon, cache.LogisticRobot, cache.Roboport, cache.RocketLiftWeight, cache.HasNetworkData);
    }
}
