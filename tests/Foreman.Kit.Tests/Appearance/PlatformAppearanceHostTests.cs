using System.Threading.Tasks;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Platform;
using Avalonia.Threading;
using Foreman.Kit.Appearance;
using Foreman.Kit.Platform;
using Foreman.Kit.Platform.Linux;
using Foreman.Kit.Tests.Platform;
using Xunit;

namespace Foreman.Kit.Tests.Appearance {
    public class PlatformAppearanceHostTests {
        private const string Appearance = "org.freedesktop.appearance";

        private static IPlatformSettings Settings() => Application.Current!.PlatformSettings!;

        private static async Task<PlatformAppearance> CreateAsync(LinuxAccessibilityFlagsTests.FakePortal portal) {
            var appearance = new PlatformAppearance(Settings(), () => Task.FromResult<IPortalSettings?>(portal));
            await appearance.Ready;
            Dispatcher.UIThread.RunJobs();
            return appearance;
        }

        [AvaloniaFact]
        public async Task NonMacHost_TakesFlagsFromPortal_AndNeverReducesTransparency() {
            using var scope = Chrome.UseOverride(UiChrome.Kde, hostIsMac: false);
            var portal = new LinuxAccessibilityFlagsTests.FakePortal();
            portal.Values[(Appearance, "contrast")] = 1u;
            portal.Values[(Appearance, "reduced-motion")] = 1u;
            using var appearance = await CreateAsync(portal);

            Assert.True(appearance.ReduceMotion);
            Assert.Equal(ColorContrastPreference.High, appearance.ContrastPreference);
            Assert.False(appearance.ReduceTransparency);
        }

        [AvaloniaFact]
        public async Task NonMacHost_FollowsLivePortalChanges_AndRaisesChanged() {
            using var scope = Chrome.UseOverride(UiChrome.Kde, hostIsMac: false);
            var portal = new LinuxAccessibilityFlagsTests.FakePortal();
            using var appearance = await CreateAsync(portal);
            int raised = 0;
            appearance.Changed += (_, _) => raised++;
            Assert.False(appearance.ReduceMotion);
            Assert.Equal(ColorContrastPreference.NoPreference, appearance.ContrastPreference);

            portal.Raise(Appearance, "reduced-motion", 1u);
            Dispatcher.UIThread.RunJobs();
            portal.Raise(Appearance, "contrast", 1u);
            Dispatcher.UIThread.RunJobs();

            Assert.True(appearance.ReduceMotion);
            Assert.Equal(ColorContrastPreference.High, appearance.ContrastPreference);
            Assert.Equal(2, raised);
        }

        [AvaloniaFact]
        public async Task NonMacHost_WithoutPortal_LeavesFlagsOff() {
            using var scope = Chrome.UseOverride(UiChrome.Kde, hostIsMac: false);
            var appearance = new PlatformAppearance(Settings(), () => Task.FromResult<IPortalSettings?>(null));
            await appearance.Ready;
            Dispatcher.UIThread.RunJobs();

            Assert.False(appearance.ReduceMotion);
            Assert.False(appearance.ReduceTransparency);
            appearance.Dispose();
        }

        private sealed class DisposablePortal : LinuxAccessibilityFlagsTests.FakePortal, System.IAsyncDisposable {
            public int Disposed { get; private set; }

            public ValueTask DisposeAsync() {
                Disposed++;
                return ValueTask.CompletedTask;
            }
        }

        [AvaloniaFact]
        public async Task NonMacHost_DisposedBeforePortalConnects_DisposesThePortal() {
            using var scope = Chrome.UseOverride(UiChrome.Kde, hostIsMac: false);
            var portal = new DisposablePortal();
            var gate = new TaskCompletionSource<IPortalSettings?>();
            var appearance = new PlatformAppearance(Settings(), () => gate.Task);

            appearance.Dispose();
            gate.SetResult(portal);
            await appearance.Ready;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(1, portal.Disposed);
        }

        [AvaloniaFact]
        public async Task NonMacHost_PortalSourceThrows_ReadyCompletesWithFlagsOff() {
            using var scope = Chrome.UseOverride(UiChrome.Kde, hostIsMac: false);
            var appearance = new PlatformAppearance(Settings(), () => throw new System.InvalidOperationException());

            await appearance.Ready;

            Assert.False(appearance.ReduceMotion);
            Assert.Equal(ColorContrastPreference.NoPreference, appearance.ContrastPreference);
            appearance.Dispose();
        }

        [AvaloniaFact]
        public void MacHost_IncludingPreview_IgnoresThePortal() {
            using var scope = Chrome.UseOverride(UiChrome.Kde, hostIsMac: true);
            var portal = new LinuxAccessibilityFlagsTests.FakePortal();
            portal.Values[(Appearance, "reduced-motion")] = 1u;
            var appearance = new PlatformAppearance(Settings(), () => Task.FromResult<IPortalSettings?>(portal));

            Assert.Empty(portal.Reads);
            Assert.Equal(Foreman.Kit.Platform.Mac.MacAccessibilityFlags.ReduceMotion, appearance.ReduceMotion);
            appearance.Dispose();
        }
    }
}
