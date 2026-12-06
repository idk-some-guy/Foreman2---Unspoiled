using Foreman.DataCaching.DataTypes;
using Foreman.Models.Networks;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Foreman.Core.Tests.Networks {
    [TestClass]
    public class SiloMathTests : ForemanTestBase {
        [TestMethod]
        public void ItemsPerRocket_Vanilla() {
            Assert.AreEqual(1000, SiloMath.ItemsPerRocket(1_000_000, 1000));
            Assert.AreEqual(333333, SiloMath.ItemsPerRocket(1_000_000, 3));
            Assert.AreEqual(3, SiloMath.ItemsPerRocket(1_000_000, 1_000_000d / 3));
        }

        [TestMethod]
        public void ItemsPerRocket_ZeroWeight_IsZero() {
            Assert.AreEqual(0, SiloMath.ItemsPerRocket(1_000_000, 0));
            Assert.AreEqual(0, SiloMath.ItemsPerRocket(1_000_000, -5));
        }

        [TestMethod]
        public void WeightlessItem_IsNotLaunchable() {
            GraphBuilder builder = GraphBuilder.Create();
            GraphBuilder.SiloBuilder silo = builder.Silo().Launchable("plate");
            builder.Build();
            var item = (ItemPrototype)silo.Pair("plate").Item!;
            Assert.IsTrue(item.IsLaunchable);
            item.Weight = 0;

            Assert.IsFalse(item.IsLaunchable);
        }

        [TestMethod]
        public void Cycle_OverlapAndSerial() {
            Assert.AreEqual(150, SiloMath.CycleSeconds(150, 40, true), 1e-9);
            Assert.AreEqual(190, SiloMath.CycleSeconds(150, 40, false), 1e-9);
        }

        [TestMethod]
        public void CraftSeconds_ProductivityAndSpeed() {
            Assert.AreEqual(150, SiloMath.CraftSecondsPerRocket(50, 0, 3, 1), 1e-9);
            Assert.AreEqual(100, SiloMath.CraftSecondsPerRocket(50, 0.5, 3, 1), 1e-9);
            Assert.AreEqual(200d / 3, SiloMath.CraftSecondsPerRocket(50, 0.5, 3, 1.5), 1e-9);
        }

        [TestMethod]
        public void Silos_RoundUpWithSnap() {
            Assert.AreEqual(2, SiloMath.Silos(1, 100));
            Assert.AreEqual(1, SiloMath.Silos(0.6, 100));
            Assert.AreEqual(1, SiloMath.Silos(0.6 + 1e-12, 100));
            Assert.AreEqual(0, SiloMath.Silos(0, 100));
        }
    }
}
