using Foreman.App.Platform.Linux;
using Foreman.Kit.Platform;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public class LinuxIssueInfoTests {
        private const string Fedora = "NAME=\"Fedora Linux\"\nPRETTY_NAME=\"Fedora Linux 41 (KDE Plasma)\"\n";

        [Fact]
        public void Prefill() => Assert.Equal(
            "Foreman 2 2.2.0 · Linux Fedora Linux 41 (KDE Plasma) · KDE · wayland · x64 · chrome kde",
            LinuxIssueInfo.Describe("2.2.0", k => k switch { "XDG_CURRENT_DESKTOP" => "KDE", "XDG_SESSION_TYPE" => "wayland", _ => null },
                Fedora, "x64", UiChrome.Kde));

        [Fact]
        public void GnomeChromeAndX11Session() => Assert.Equal(
            "Foreman 2 2.2.0 · Linux Ubuntu 24.04.1 LTS · ubuntu:GNOME · x11 · arm64 · chrome gnome",
            LinuxIssueInfo.Describe("2.2.0", k => k switch { "XDG_CURRENT_DESKTOP" => "ubuntu:GNOME", "XDG_SESSION_TYPE" => "x11", _ => null },
                "PRETTY_NAME='Ubuntu 24.04.1 LTS'\nNAME=\"Ubuntu\"\n", "arm64", UiChrome.Gnome));

        [Fact]
        public void NameIsUsedWhenThereIsNoPrettyName() => Assert.Equal(
            "Foreman 2 2.2.0 · Linux Arch Linux · KDE · wayland · x64 · chrome kde",
            LinuxIssueInfo.Describe("2.2.0", k => k switch { "XDG_CURRENT_DESKTOP" => "KDE", "XDG_SESSION_TYPE" => "wayland", _ => null },
                "ID=arch\nNAME=\"Arch Linux\"\n", "x64", UiChrome.Kde));

        [Fact]
        public void MissingPiecesReadUnknown() => Assert.Equal(
            "Foreman 2 2.2.0 · Linux unknown · unknown · unknown · x64 · chrome kde",
            LinuxIssueInfo.Describe("2.2.0", _ => null, null, "x64", UiChrome.Kde));

        [Fact]
        public void EmptyEnvironmentValuesReadUnknown() => Assert.Equal(
            "Foreman 2 Beta · Linux unknown · unknown · unknown · x64 · chrome gnome",
            LinuxIssueInfo.Describe("Beta", _ => "", "# comment\nVERSION_ID=1\n", "x64", UiChrome.Gnome));

        [Fact]
        public void SourcesOverrideFeedsTheCurrentDescription() {
            using var sources = LinuxIssueInfo.UseSources(k => k == "XDG_CURRENT_DESKTOP" ? "GNOME" : null, () => "NAME=\"Debian\"\n");

            string text = LinuxIssueInfo.Current("2.2.0", UiChrome.Gnome);

            Assert.StartsWith("Foreman 2 2.2.0 · Linux Debian · GNOME · unknown · ", text);
            Assert.EndsWith(" · chrome gnome", text);
        }
    }
}
