using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Foreman.Kit.Platform;
using System;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public sealed class WindowChromeClassesTests : IDisposable {
        public void Dispose() => MacPins.CloseAll();

        [AvaloniaFact]
        public void KdePreviewTagsEveryWindow() {
            using var chrome = Chrome.UseOverride(UiChrome.Kde, hostIsMac: true);
            foreach (Window window in MacFramePinTests.AllWindowTypes.Select(MacPins.Create)) {
                Assert.Contains("platform-linux", window.Classes);
                Assert.Contains("chrome-kde", window.Classes);
                Assert.Contains("host-mac", window.Classes);
            }
        }

        [AvaloniaFact]
        public void GnomeOnLinuxTagsEveryWindow() {
            using var chrome = Chrome.UseOverride(UiChrome.Gnome, hostIsMac: false);
            foreach (Window window in MacFramePinTests.AllWindowTypes.Select(MacPins.Create)) {
                Assert.Contains("platform-linux", window.Classes);
                Assert.Contains("chrome-gnome", window.Classes);
                Assert.DoesNotContain("host-mac", window.Classes);
            }
        }
    }
}
