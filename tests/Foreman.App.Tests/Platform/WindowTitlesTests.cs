using Foreman.App.Platform;
using Foreman.Kit.Platform;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public class WindowTitlesTests {
        [Fact]
        public void MainTitles() {
            Assert.Equal("Megabase [modified] — Foreman 2", WindowTitles.Main("Megabase", true, UiChrome.Kde));
            Assert.Equal("Megabase — Foreman 2", WindowTitles.Main("Megabase", false, UiChrome.Kde));
            Assert.Equal("Megabase — Foreman 2", WindowTitles.Main("Megabase", true, UiChrome.Gnome));
            Assert.Equal("Megabase — Foreman 2", WindowTitles.Main("Megabase", false, UiChrome.Gnome));
        }

        [Fact]
        public void MainTitleOnTheMacIsTheEditedSuffixForm() {
            Assert.Equal("Megabase — Edited", WindowTitles.Main("Megabase", true, UiChrome.Mac));
            Assert.Equal("Megabase", WindowTitles.Main("Megabase", false, UiChrome.Mac));
        }

        [Theory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void ResearchTitleCarriesTheGraphName(UiChrome chrome) =>
            Assert.Equal("Research — Megabase — Foreman 2", WindowTitles.Research("Megabase", chrome));

        [Fact]
        public void ResearchTitleMiddleTruncatesTheGraphNameAtForty() {
            string name = new string('a', 25) + new string('b', 25);
            string title = WindowTitles.Research(name, UiChrome.Kde);
            Assert.Equal("Research — aaaaaaaaaaaaaaaaaaaa…bbbbbbbbbbbbbbbbbbb — Foreman 2", title);
            Assert.Contains("…", title);
        }

        [Fact]
        public void ResearchTitleOnTheMacStaysResearch() =>
            Assert.Equal("Research", WindowTitles.Research("Megabase", UiChrome.Mac));

        [Theory]
        [InlineData("Add to Graph", "Add to Graph — Foreman 2")]
        [InlineData("Graph Summary", "Graph Summary — Foreman 2")]
        [InlineData("Preset Comparator", "Preset Comparator — Foreman 2")]
        [InlineData("Loading Preset", "Loading Preset — Foreman 2")]
        [InlineData("Configure", "Configure — Foreman 2")]
        [InlineData("Foreman 2", "Foreman 2")]
        [InlineData("About Foreman 2", "About Foreman 2")]
        public void FixedTitlesOnLinux(string name, string expected) {
            Assert.Equal(expected, WindowTitles.Fixed(name, UiChrome.Kde));
            Assert.Equal(expected, WindowTitles.Fixed(name, UiChrome.Gnome));
        }

        [Theory]
        [InlineData("Add to Graph")]
        [InlineData("Foreman 2")]
        public void FixedTitlesOnTheMacAreUnchanged(string name) =>
            Assert.Equal(name, WindowTitles.Fixed(name, UiChrome.Mac));
    }
}
