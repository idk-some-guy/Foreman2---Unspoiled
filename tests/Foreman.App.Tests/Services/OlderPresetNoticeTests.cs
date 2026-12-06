using Avalonia.Headless.XUnit;
using Foreman.App.Services;
using Foreman.App.Tests.support;
using Foreman.App.Views.Networks;
using Foreman.Kit.Platform;
using Foreman.Models.Networks;
using Xunit;

namespace Foreman.App.Tests.Services {
    public sealed class OlderPresetNoticeTests {
        [AvaloniaTheory]
        [InlineData(UiChrome.Mac, true, "“Space Age” was made by an older version of Foreman. Update it from Factorio in Settings > Presets to count silos.")]
        [InlineData(UiChrome.Kde, false, "“Space Age” was made by an older version of Foreman. Import it again from Factorio in Settings > Presets to count silos.")]
        [InlineData(UiChrome.Gnome, false, "“Space Age” was made by an older version of Foreman. Import it again from Factorio in Preferences > Presets to count silos.")]
        public void TheSentenceFollowsTheChrome(UiChrome chrome, bool hostIsMac, string expected) {
            using var scope = ChromeScope.Open(chrome, hostIsMac);

            Assert.Equal(expected, OlderPresetNotice.For("Space Age", "silos"));
        }

        [AvaloniaFact]
        public void TheNetworkTooltipUsesTheGnomeWording() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);

            Assert.Equal("“Space Age” was made by an older version of Foreman. Import it again from Factorio in Preferences > Presets to count trains.", NetworkText.NoDataTooltip("Space Age", NetworkKind.Train));
        }
    }
}
