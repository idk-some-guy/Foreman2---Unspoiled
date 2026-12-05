using Foreman.DataCaching.DataTypes;
using Foreman.Models.Logistics;
using Foreman.Models.Research;
using System;
using System.Collections.Generic;

namespace Foreman.Models.Networks {
    public static class NetworkMath {
        public static double TrainCapacity(ItemQualityPair item, int wagons, ICargoWagon? cargo, IFluidWagon? fluid) {
            if (wagons <= 0)
                return 0;
            if (item.Item is IFluid)
                return fluid is null ? 0 : Math.Max(0, wagons * fluid.Capacity);
            return cargo is null || item.Item is not IItem value ? 0 : Math.Max(0, (double)wagons * cargo.Slots * value.StackSize);
        }

        public static double LoadsPerMinute(double ratePerSec, double trainCapacity, int wagons) =>
            ratePerSec <= 0 || trainCapacity <= 0 || wagons <= 0 ? 0 : 60 * ratePerSec / (trainCapacity / wagons);

        public static int Trains(double roundTripSeconds, IEnumerable<(double RatePerSec, double Capacity)> items) {
            if (roundTripSeconds <= 0)
                return 0;
            double ratio = 0;
            foreach ((double rate, double capacity) in items)
                if (rate > 0 && capacity > 0)
                    ratio += rate / capacity;
            return Snap(roundTripSeconds * ratio);
        }

        public static double FillSeconds(double trainCapacity, double unitRatePerSec, int perWagon, int wagons) {
            double rate = unitRatePerSec * perWagon * wagons;
            return trainCapacity <= 0 || rate <= 0 ? 0 : trainCapacity / rate;
        }

        public static int Stations(double fillSeconds, double ratePerSec, double trainCapacity) =>
            fillSeconds <= 0 || ratePerSec <= 0 || trainCapacity <= 0 ? 0 : Snap(fillSeconds * ratePerSec / trainCapacity);

        public static double FlightSeconds(double distanceTiles, IRobot robot, ResearchState research) {
            double speed = robot.SpeedTilesPerSecond * (1 + (research.RobotSpeed ?? 0));
            return distanceTiles <= 0 || speed <= 0 ? 0 : 2 * distanceTiles / speed;
        }

        public static int RobotCargo(IRobot robot, ResearchState research) =>
            Math.Max(0, robot.Payload + (int)Math.Floor(research.RobotCargo ?? 0));

        public static double EnergyPerTrip(double distanceTiles, double flightSeconds, IRobot robot) =>
            distanceTiles <= 0 ? 0 : 2 * distanceTiles * robot.EnergyPerTile + Math.Max(0, flightSeconds) * robot.IdleWatts;

        public static double ChargeSeconds(double energyPerTrip, IRoboport roboport) =>
            energyPerTrip <= 0 || roboport.ChargingWatts <= 0 ? 0 : energyPerTrip / roboport.ChargingWatts;

        public static int Robots(double totalRatePerSec, int cargo, double flightSeconds, double chargeSeconds) =>
            totalRatePerSec <= 0 || cargo <= 0 || flightSeconds + chargeSeconds <= 0 ? 0 : Snap(totalRatePerSec / cargo * (flightSeconds + chargeSeconds));

        public static int Roboports(double totalRatePerSec, int cargo, double energyPerTrip, IRoboport roboport) {
            double supply = roboport.ChargingWatts * roboport.ChargingStations;
            return totalRatePerSec <= 0 || cargo <= 0 || energyPerTrip <= 0 || supply <= 0 ? 0 : Snap(totalRatePerSec / cargo * energyPerTrip / supply);
        }

        private static int Snap(double ratio) => ratio <= LogisticsMath.Epsilon ? 0 : LogisticsMath.CeilSnapped(ratio);
    }
}
