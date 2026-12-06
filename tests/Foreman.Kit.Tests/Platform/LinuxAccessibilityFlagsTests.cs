using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Foreman.Kit.Platform.Linux;
using Tmds.DBus.Protocol;
using Xunit;

namespace Foreman.Kit.Tests.Platform {
    public class LinuxAccessibilityFlagsTests {
        internal class FakePortal : IPortalSettings {
            public Dictionary<(string, string), object?> Values { get; } = [];
            public List<(string, string)> Reads { get; } = [];
            public bool Throw { get; set; }

            public event Action<string, string, object?>? SettingChanged;

            public Task<object?> ReadOneAsync(string settingsNamespace, string key) {
                Reads.Add((settingsNamespace, key));
                if (Throw)
                    throw new InvalidOperationException();
                return Task.FromResult(Values.GetValueOrDefault((settingsNamespace, key)));
            }

            public void Raise(string settingsNamespace, string key, object? value) => SettingChanged?.Invoke(settingsNamespace, key, value);
        }

        private const string Appearance = "org.freedesktop.appearance";

        [Theory]
        [InlineData(0u, false)]
        [InlineData(1u, true)]
        [InlineData(7u, false)]
        [InlineData(null, false)]
        public void Values(uint? value, bool expected) => Assert.Equal(expected, LinuxAccessibilityFlags.ParseFlag(value));

        [Fact]
        public void ParseFlag_AcceptsWrappedVariant_AndRejectsOtherShapes() {
            Assert.True(LinuxAccessibilityFlags.ParseFlag(VariantValue.Variant(VariantValue.UInt32(1u))));
            Assert.False(LinuxAccessibilityFlags.ParseFlag(VariantValue.Variant(VariantValue.UInt32(0u))));
            Assert.False(LinuxAccessibilityFlags.ParseFlag("1"));
        }

        [Fact]
        public void ParseFlag_AcceptsBools_PlainAndWrapped() {
            Assert.True(LinuxAccessibilityFlags.ParseFlag(true));
            Assert.False(LinuxAccessibilityFlags.ParseFlag(false));
            Assert.True(LinuxAccessibilityFlags.ParseFlag(VariantValue.Bool(true)));
            Assert.False(LinuxAccessibilityFlags.ParseFlag(VariantValue.Variant(VariantValue.Bool(false))));
            Assert.True(LinuxAccessibilityFlags.ParseFlag(VariantValue.Variant(VariantValue.Bool(true))));
        }

        [Fact]
        public async Task Start_ReadsBothKeys() {
            var portal = new FakePortal();
            portal.Values[(Appearance, "contrast")] = 1u;
            portal.Values[(Appearance, "reduced-motion")] = 0u;
            using var flags = await LinuxAccessibilityFlags.StartAsync(portal);

            Assert.True(flags.IncreaseContrast);
            Assert.False(flags.ReduceMotion);
            Assert.Contains((Appearance, "contrast"), portal.Reads);
            Assert.Contains((Appearance, "reduced-motion"), portal.Reads);
        }

        [Fact]
        public async Task SettingChanged_RaisesChangedWithNewValues() {
            var portal = new FakePortal();
            using var flags = await LinuxAccessibilityFlags.StartAsync(portal);
            int raised = 0;
            flags.Changed += (_, _) => raised++;

            portal.Raise(Appearance, "contrast", 1u);
            portal.Raise(Appearance, "reduced-motion", 1u);

            Assert.True(flags.IncreaseContrast);
            Assert.True(flags.ReduceMotion);
            Assert.Equal(2, raised);

            portal.Raise(Appearance, "contrast", 0u);
            Assert.False(flags.IncreaseContrast);
            Assert.Equal(3, raised);
        }

        [Fact]
        public async Task SettingChanged_ForOtherKeysOrUnchangedValues_DoesNotRaise() {
            var portal = new FakePortal();
            using var flags = await LinuxAccessibilityFlags.StartAsync(portal);
            int raised = 0;
            flags.Changed += (_, _) => raised++;

            portal.Raise(Appearance, "color-scheme", 1u);
            portal.Raise("other", "contrast", 1u);
            portal.Raise(Appearance, "contrast", 0u);

            Assert.Equal(0, raised);
            Assert.False(flags.IncreaseContrast);
        }

        [Fact]
        public async Task NullPortal_LeavesBothFalse() {
            using var flags = await LinuxAccessibilityFlags.StartAsync(null);

            Assert.False(flags.IncreaseContrast);
            Assert.False(flags.ReduceMotion);
        }

        [Fact]
        public async Task ReadFailuresAndWrongTypes_LeaveFlagsFalse() {
            var throwing = new FakePortal { Throw = true };
            using (var flags = await LinuxAccessibilityFlags.StartAsync(throwing)) {
                Assert.False(flags.IncreaseContrast);
                Assert.False(flags.ReduceMotion);
            }

            var wrong = new FakePortal();
            wrong.Values[(Appearance, "contrast")] = "high";
            using var wrongFlags = await LinuxAccessibilityFlags.StartAsync(wrong);
            Assert.False(wrongFlags.IncreaseContrast);
            Assert.False(wrongFlags.ReduceMotion);
        }

        [Fact]
        public async Task Dispose_StopsListening() {
            var portal = new FakePortal();
            var flags = await LinuxAccessibilityFlags.StartAsync(portal);
            int raised = 0;
            flags.Changed += (_, _) => raised++;
            flags.Dispose();

            portal.Raise(Appearance, "contrast", 1u);

            Assert.Equal(0, raised);
        }
    }
}
