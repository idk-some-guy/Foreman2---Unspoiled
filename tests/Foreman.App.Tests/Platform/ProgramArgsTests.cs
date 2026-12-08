using Foreman.Kit.Platform;
using System.Collections.Generic;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public class ProgramArgsTests {
        [Fact]
        public void GalleryIsStillReadAndChromeIsConsumed() {
            ProgramArgs a = ProgramArgs.Parse(["--gallery", "--chrome", "kde", "/tmp/a.fjson"]);
            Assert.True(a.Gallery);
            Assert.Equal(["/tmp/a.fjson"], a.Files);
            Assert.Equal(["/tmp/b.fjson"], ProgramArgs.Parse(["--chrome=gnome", "/tmp/b.fjson"]).Files);
        }

        [Fact]
        public void DanglingChromeSwitchIsIgnored() {
            Assert.Equal(["/tmp/a.fjson"], ProgramArgs.Parse(["/tmp/a.fjson", "--chrome"]).Files);
            Assert.Equal(["/tmp/a.fjson"], ProgramArgs.Parse(["--chrome=", "/tmp/a.fjson"]).Files);
            var lines = new List<string>();
            Assert.Equal(UiChrome.Mac, Chrome.Resolve(["/tmp/a.fjson", "--chrome"], _ => null, true, lines.Add));
            Assert.Equal(["Ignoring chrome override ''."], lines);
        }

        [Fact]
        public void ChromeKeepsTheNextArgumentWhenItIsNotAChromeName() {
            Assert.Equal(["/tmp/g.fjson"], ProgramArgs.Parse(["--chrome", "/tmp/g.fjson"]).Files);
            Assert.Empty(ProgramArgs.Parse(["--chrome", "MAC"]).Files);
            var lines = new List<string>();
            Assert.Equal(UiChrome.Mac, Chrome.Resolve(["--chrome", "/tmp/g.fjson"], _ => null, true, lines.Add));
            Assert.Equal(["Ignoring chrome override '/tmp/g.fjson'."], lines);
        }

        [Fact]
        public void NoArgumentsMeansNoGalleryAndNoFiles() {
            ProgramArgs a = ProgramArgs.Parse([]);
            Assert.False(a.Gallery);
            Assert.Empty(a.Files);
        }
    }
}
