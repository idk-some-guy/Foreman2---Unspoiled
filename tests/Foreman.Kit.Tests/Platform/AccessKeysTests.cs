using Foreman.Kit.Platform;
using Xunit;

namespace Foreman.Kit.Tests.Platform {
    public class AccessKeysTests {
        [Fact]
        public void LabelStripsUnderscoreOnMacOnly() {
            Assert.Equal("Delete", AccessKeys.Label("_Delete", UiChrome.Mac));
            Assert.Equal("_Delete", AccessKeys.Label("_Delete", UiChrome.Kde));
            Assert.Equal("_Delete", AccessKeys.Label("_Delete", UiChrome.Gnome));
        }

        [Fact]
        public void LabelReadsTheCurrentChrome() {
            using (Chrome.UseOverride(UiChrome.Mac, true))
                Assert.Equal("Delete", AccessKeys.Label("_Delete"));
            using (Chrome.UseOverride(UiChrome.Kde, false))
                Assert.Equal("_Delete", AccessKeys.Label("_Delete"));
        }

        [Fact]
        public void EscapeDoublesUnderscoresOnLinux() {
            using (Chrome.UseOverride(UiChrome.Gnome, false))
                Assert.Equal("iron__gears", AccessKeys.Escape("iron_gears"));
            using (Chrome.UseOverride(UiChrome.Mac, true))
                Assert.Equal("iron_gears", AccessKeys.Escape("iron_gears"));
        }
    }
}
