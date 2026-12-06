using Avalonia;
using Avalonia.Headless.XUnit;
using Foreman.Kit;
using Foreman.App.Tests.support;
using Xunit;

namespace Foreman.App.Tests {
    public class AppearanceIsolationTests {
        [AvaloniaFact]
        public void FreshInstall_UsesTheFixedAppearance_NotTheMachinesAccessibilitySettings() {
            var app = (App)Application.Current!;
            app.InstallAppearance(null);

            Assert.IsType<FixedAppearance>(app.Appearance);
            Assert.False(Motion.ReduceMotion);
        }
    }
}
