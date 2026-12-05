using Foreman.Models.Logistics;
using System;

namespace Foreman.Models.Networks {
    public static class SiloMath {
        public static int ItemsPerRocket(double liftWeight, double itemWeight) =>
            itemWeight <= 0 ? 0 : (int)Math.Floor(liftWeight / itemWeight + 1e-9);

        public static double CraftSecondsPerRocket(int partsPerRocket, double productivity, double partCraftSeconds, double craftingSpeed) =>
            partsPerRocket / (1 + productivity) * partCraftSeconds / craftingSpeed;

        public static double CycleSeconds(double craftSeconds, double launchSeconds, bool craftsDuringLaunch) =>
            craftsDuringLaunch ? Math.Max(craftSeconds, launchSeconds) : craftSeconds + launchSeconds;

        public static int Silos(double rocketsPerMinute, double cycleSeconds) =>
            rocketsPerMinute <= 0 || cycleSeconds <= 0 ? 0 : LogisticsMath.CeilSnapped(rocketsPerMinute * cycleSeconds / 60);
    }
}
