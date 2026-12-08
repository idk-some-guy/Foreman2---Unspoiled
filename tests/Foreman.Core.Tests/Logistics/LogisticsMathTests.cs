using Foreman.DataCaching.DataTypes;
using Foreman.Models.Logistics;
using Foreman.Models.Research;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.Core.Tests.Logistics {
    [TestClass]
    public class LogisticsMathTests {
        private static readonly IBelt Belt15 = TestPrototypeFactory.Belt("transport-belt", 15);

        private static ResearchState Research(params (ResearchField Field, double Value)[] values) {
            Dictionary<ResearchField, double> map = [];
            foreach ((ResearchField field, double value) in values)
                map[field] = value;
            return new ResearchState(null, map, map, new Dictionary<string, double>(), new Dictionary<string, double>(), []);
        }

        [TestMethod]
        public void Lanes_BelowHalf_IsOneLane() => Assert.AreEqual(1, LogisticsMath.LanesFor(3, 15));

        [TestMethod]
        public void Lanes_AtHalf_IsOneLane() => Assert.AreEqual(1, LogisticsMath.LanesFor(7.5, 15));

        [TestMethod]
        public void Lanes_AboveHalf_IsOneBelt() => Assert.AreEqual(2, LogisticsMath.LanesFor(9, 15));

        [TestMethod]
        public void Lanes_AtOne_IsOneBelt() => Assert.AreEqual(2, LogisticsMath.LanesFor(15, 15));

        [TestMethod]
        public void Lanes_OneAndAQuarter() => Assert.AreEqual(3, LogisticsMath.LanesFor(18.75, 15));

        [TestMethod]
        public void Lanes_SeveralBelts() {
            Assert.AreEqual(7, LogisticsMath.LanesFor(50, 15));
            Assert.AreEqual(7, LogisticsMath.LanesFor(52.5, 15));
            Assert.AreEqual(8, LogisticsMath.LanesFor(53, 15));
        }

        [TestMethod]
        public void Lanes_ZeroRate_IsZero() => Assert.AreEqual(0, LogisticsMath.LanesFor(0, 15));

        [TestMethod]
        public void Lanes_RateWithinEpsilonOfBoundary_RoundsToBoundary() {
            Assert.AreEqual(1, LogisticsMath.LanesFor(7.5 + 1e-10, 15));
            Assert.AreEqual(2, LogisticsMath.LanesFor(15 + 1e-10, 15));
        }

        [TestMethod]
        public void Capacity_Stacked_WithResearch() {
            (double capacity, bool applied) = LogisticsMath.BeltCapacity(Belt15, true, Research((ResearchField.BeltStackBonus, 3)));

            Assert.AreEqual(60, capacity, 1e-9);
            Assert.IsTrue(applied);
        }

        [TestMethod]
        public void Capacity_Stacked_WithoutResearch() {
            (double none, bool noneApplied) = LogisticsMath.BeltCapacity(Belt15, true, ResearchState.None);
            (double zero, bool zeroApplied) = LogisticsMath.BeltCapacity(Belt15, true, Research((ResearchField.BeltStackBonus, 0)));

            Assert.AreEqual(15, none, 1e-9);
            Assert.IsFalse(noneApplied);
            Assert.AreEqual(15, zero, 1e-9);
            Assert.IsFalse(zeroApplied);
        }

        [TestMethod]
        public void CycleTicks_Vanilla() {
            Assert.AreEqual(76, LogisticsMath.CycleTicks(TestPrototypeFactory.Inserter("burner-inserter", 0.013)));
            Assert.AreEqual(70, LogisticsMath.CycleTicks(TestPrototypeFactory.Inserter("inserter", 0.014)));
            Assert.AreEqual(50, LogisticsMath.CycleTicks(TestPrototypeFactory.Inserter("long-handed-inserter", 0.02, extension: 0.0457, pickup: 2, drop: 2.2)));
            Assert.AreEqual(24, LogisticsMath.CycleTicks(TestPrototypeFactory.Inserter("fast-inserter", 0.04)));
            Assert.AreEqual(24, LogisticsMath.CycleTicks(TestPrototypeFactory.Inserter("bulk-inserter", 0.04, bulk: true)));
        }

        [TestMethod]
        public void CycleTicks_SlowExtensionBinds() {
            IInserter inserter = TestPrototypeFactory.Inserter("slow", 0.04, extension: 0.01, pickup: 1, drop: 2);

            Assert.AreEqual(100, LogisticsMath.LegTicks(inserter));
            Assert.AreEqual(200, LogisticsMath.CycleTicks(inserter));
        }

        [TestMethod]
        public void Hand_Inserter_ResearchZeroAndBonus() {
            IInserter inserter = TestPrototypeFactory.Inserter("inserter", 0.014);

            Assert.AreEqual(1, LogisticsMath.Hand(inserter, ResearchState.None, false).Hand);
            Assert.AreEqual(3, LogisticsMath.Hand(inserter, Research((ResearchField.InserterStackBonus, 2)), false).Hand);
        }

        [TestMethod]
        public void Hand_Bulk_UsesBulkBonus() {
            IInserter bulk = TestPrototypeFactory.Inserter("bulk", 0.04, stackBonus: 1, bulk: true);

            Assert.AreEqual(2, LogisticsMath.Hand(bulk, ResearchState.None, false).Hand);
            Assert.AreEqual(12, LogisticsMath.Hand(bulk, Research((ResearchField.BulkInserterCapacityBonus, 10)), false).Hand);
            Assert.AreEqual(12, LogisticsMath.Hand(bulk, Research((ResearchField.BulkInserterCapacityBonus, 10), (ResearchField.InserterStackBonus, 5)), false).Hand);
        }

        [TestMethod]
        public void Hand_NoStackBonus_IgnoresResearch() {
            IInserter inserter = TestPrototypeFactory.Inserter("burner", 0.013, usesStackBonus: false);

            Assert.AreEqual(1, LogisticsMath.Hand(inserter, Research((ResearchField.InserterStackBonus, 2)), false).Hand);
        }

        [TestMethod]
        public void Hand_StackedBeltCapsAtMaxBeltStack() {
            IInserter bulk = TestPrototypeFactory.Inserter("bulk", 0.04, stackBonus: 1, bulk: true, maxBeltStack: 4);

            (int capped, bool cappedByBelt) = LogisticsMath.Hand(bulk, Research((ResearchField.BulkInserterCapacityBonus, 10), (ResearchField.BeltStackBonus, 3)), true);
            (int uncapped, bool uncappedByBelt) = LogisticsMath.Hand(bulk, Research((ResearchField.BulkInserterCapacityBonus, 10), (ResearchField.BeltStackBonus, 0)), true);

            Assert.AreEqual(4, capped);
            Assert.IsTrue(cappedByBelt);
            Assert.AreEqual(12, uncapped);
            Assert.IsFalse(uncappedByBelt);
        }

        [TestMethod]
        public void InserterRate_Fast() =>
            Assert.AreEqual(60.0 / 24, LogisticsMath.InserterRate(TestPrototypeFactory.Inserter("fast", 0.04), ResearchState.None, false), 1e-9);

        [TestMethod]
        public void Inserters_PerMachine() {
            double fast = LogisticsMath.InserterRate(TestPrototypeFactory.Inserter("fast", 0.04), ResearchState.None, false);
            double basic = LogisticsMath.InserterRate(TestPrototypeFactory.Inserter("inserter", 0.014), ResearchState.None, false);

            Assert.AreEqual(3, LogisticsMath.InsertersFor(7.5, fast));
            Assert.AreEqual(1, LogisticsMath.InsertersFor(0.83, basic));
            Assert.AreEqual(2, LogisticsMath.InsertersFor(0.9, basic));
        }

        [TestMethod]
        public void Inserters_RatioWithinToleranceOfWholeNumber_DoesNotRoundUp() =>
            Assert.AreEqual(1, LogisticsMath.InsertersFor(2.5000000125, 2.5));

        [TestMethod]
        public void Inserters_ZeroBuildings_AreZero() => Assert.AreEqual(0, LogisticsMath.InsertersFor(0, 2.5));

        [TestMethod]
        public void Pumps_CeilOfRate() {
            IPump pump = TestPrototypeFactory.Pump("pump", 1200);

            Assert.AreEqual(2, LogisticsMath.PumpsFor(1800, pump));
            Assert.AreEqual(1, LogisticsMath.PumpsFor(1200, pump));
            Assert.AreEqual(1, LogisticsMath.PumpsFor(1200.0000001, pump));
        }

        [TestMethod]
        public void BySpeed_InsertersRankByInserterRate() {
            IInserter burner = TestPrototypeFactory.Inserter("burner", 0.013);
            IInserter basic = TestPrototypeFactory.Inserter("inserter", 0.014);
            IInserter fast = TestPrototypeFactory.Inserter("fast", 0.04);

            CollectionAssert.AreEqual(new[] { "burner", "inserter", "fast" }, LogisticsMath.BySpeed([fast, basic, burner]).Select(i => i.Name).ToArray());
        }
    }
}
