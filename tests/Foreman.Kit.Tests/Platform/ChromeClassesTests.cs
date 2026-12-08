using Foreman.Kit.Platform;
using Xunit;

namespace Foreman.Kit.Tests.Platform {
    public class ChromeClassesTests {
        [Fact]
        public void MacOnAMacHostAddsNoClass() => Assert.Empty(ChromeClasses.For(UiChrome.Mac, hostIsMac: true));

        [Fact]
        public void KdeOnLinux() => Assert.Equal(["platform-linux", "chrome-kde"], ChromeClasses.For(UiChrome.Kde, hostIsMac: false));

        [Fact]
        public void GnomePreviewOnAMacHost() => Assert.Equal(["platform-linux", "chrome-gnome", "host-mac"], ChromeClasses.For(UiChrome.Gnome, hostIsMac: true));
    }
}
