using Foreman;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using Foreman.Models.Research;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;

namespace Foreman.Core.Tests.Networks {
    [TestClass]
    public class NetworkMathTests : ForemanTestBase {
        private static readonly IInserter Fast = TestPrototypeFactory.Inserter("fast-inserter", 0.04);
        private static readonly IRobot Bot = TestPrototypeFactory.Robot("logistic-robot", 3);
        private static readonly IRoboport Port = TestPrototypeFactory.Roboport("roboport", 1e6, 4);

        private static ItemQualityPair Plate(out DataCache cache) {
            cache = new DataCache(false);
            var subgroup = new SubgroupPrototype(cache, "§§test:subgroup", "z");
            var quality = new QualityPrototype(cache, "normal", "Normal", "a");
            ItemPrototype item = TestDataCacheHelper.GetOrCreateItem(cache, subgroup, "plate");
            item.StackSize = 100;
            return new ItemQualityPair(item, quality);
        }

        private static ResearchState Research(params (ResearchField Field, double Value)[] values) {
            Dictionary<ResearchField, double> map = [];
            foreach ((ResearchField field, double value) in values)
                map[field] = value;
            return new ResearchState(null, map, map, new Dictionary<string, double>(), new Dictionary<string, double>(), []);
        }

        private static double Capacity => 16000;

        [TestMethod]
        public void TrainCapacity_ItemsAndFluids() {
            ItemQualityPair plate = Plate(out DataCache cache);
            var water = new ItemQualityPair(TestDataCacheHelper.GetOrCreateFluid(cache, new SubgroupPrototype(cache, "§§test:fluids", "z"), "water"), plate.Quality!);

            Assert.AreEqual(Capacity, NetworkMath.TrainCapacity(plate, 4, TestPrototypeFactory.CargoWagon(40), TestPrototypeFactory.FluidWagon()));
            Assert.AreEqual(200000, NetworkMath.TrainCapacity(water, 4, TestPrototypeFactory.CargoWagon(40), TestPrototypeFactory.FluidWagon(50000)));
            Assert.AreEqual(0, NetworkMath.TrainCapacity(plate, 4, null, null));
            Assert.AreEqual(0, NetworkMath.TrainCapacity(water, 4, null, null));
            Assert.AreEqual(0, NetworkMath.TrainCapacity(plate, 0, TestPrototypeFactory.CargoWagon(40), null));
        }

        [TestMethod]
        public void Trains_BelowAtAboveOne() {
            Assert.AreEqual(1, NetworkMath.Trains(160, [(50, Capacity)]));
            Assert.AreEqual(1, NetworkMath.Trains(160, [(100, Capacity)]));
            Assert.AreEqual(2, NetworkMath.Trains(160, [(150, Capacity)]));
        }

        [TestMethod]
        public void Loads_PerMinute() {
            Assert.AreEqual(0.15, NetworkMath.LoadsPerMinute(10, Capacity, 4), 1e-9);
        }

        [TestMethod]
        public void Stations_BufferedFill() {
            double fill = NetworkMath.FillSeconds(Capacity, LogisticsMath.InserterRate(Fast, ResearchState.None, false), 12, 4);

            Assert.AreEqual(133.33, fill, 0.01);
            Assert.AreEqual(1, NetworkMath.Stations(fill, 10, Capacity));
            Assert.AreEqual(2, NetworkMath.Stations(fill, 150, Capacity));
        }

        [TestMethod]
        public void Stations_Fluid_ByPump() {
            Assert.AreEqual(13.89, NetworkMath.FillSeconds(200000, 1200, 3, 4), 0.01);
        }

        [TestMethod]
        public void Robots_NoResearch() {
            double flight = NetworkMath.FlightSeconds(60, Bot, ResearchState.None);
            double energy = NetworkMath.EnergyPerTrip(60, flight, Bot);
            double charge = NetworkMath.ChargeSeconds(energy, Port);
            int cargo = NetworkMath.RobotCargo(Bot, ResearchState.None);

            Assert.AreEqual(40, flight, 1e-9);
            Assert.AreEqual(720000, energy, 1e-6);
            Assert.AreEqual(0.72, charge, 1e-9);
            Assert.AreEqual(1, cargo);
            Assert.AreEqual(408, NetworkMath.Robots(10, cargo, flight, charge));
            Assert.AreEqual(2, NetworkMath.Roboports(10, cargo, energy, Port));
        }

        [TestMethod]
        public void Robots_WithResearch() {
            ResearchState research = Research((ResearchField.RobotSpeed, 0.35), (ResearchField.RobotCargo, 1));
            double flight = NetworkMath.FlightSeconds(60, Bot, research);
            double energy = NetworkMath.EnergyPerTrip(60, flight, Bot);
            double charge = NetworkMath.ChargeSeconds(energy, Port);
            int cargo = NetworkMath.RobotCargo(Bot, research);

            Assert.AreEqual(2, cargo);
            Assert.AreEqual(152, NetworkMath.Robots(10, cargo, flight, charge));
            Assert.AreEqual(1, NetworkMath.Roboports(10, cargo, energy, Port));
        }

        [TestMethod]
        public void Counts_ZeroRate_AreZero() {
            double fill = NetworkMath.FillSeconds(Capacity, 2.5, 12, 4);

            Assert.AreEqual(0, NetworkMath.Trains(160, [(0, Capacity)]));
            Assert.AreEqual(0, NetworkMath.Stations(fill, 0, Capacity));
            Assert.AreEqual(0, NetworkMath.LoadsPerMinute(0, Capacity, 4));
            Assert.AreEqual(0, NetworkMath.Robots(0, 1, 40, 0.72));
            Assert.AreEqual(0, NetworkMath.Roboports(0, 1, 720000, Port));
        }

        [TestMethod]
        public void Counts_ZeroCapacityOrRate_NeverNanOrThrow() {
            Assert.AreEqual(0, NetworkMath.Trains(160, [(10, 0)]));
            Assert.AreEqual(0, NetworkMath.Trains(0, [(10, Capacity)]));
            Assert.AreEqual(0, NetworkMath.LoadsPerMinute(10, 0, 4));
            Assert.AreEqual(0, NetworkMath.LoadsPerMinute(10, Capacity, 0));
            Assert.AreEqual(0, NetworkMath.FillSeconds(Capacity, 0, 12, 4));
            Assert.AreEqual(0, NetworkMath.FillSeconds(0, 2.5, 12, 4));
            Assert.AreEqual(0, NetworkMath.Stations(0, 10, Capacity));
            Assert.AreEqual(0, NetworkMath.Stations(100, 10, 0));
            Assert.AreEqual(0, NetworkMath.Robots(10, 0, 40, 0.72));
            Assert.AreEqual(0, NetworkMath.Roboports(10, 0, 720000, Port));
            Assert.AreEqual(0, NetworkMath.Roboports(10, 1, 720000, TestPrototypeFactory.Roboport("dead", 0)));
            Assert.AreEqual(0, NetworkMath.ChargeSeconds(720000, TestPrototypeFactory.Roboport("dead", 0)));
            Assert.AreEqual(0, NetworkMath.FlightSeconds(60, TestPrototypeFactory.Robot("still", 0), ResearchState.None));
        }
    }
}
