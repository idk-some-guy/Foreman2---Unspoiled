using Avalonia.Input;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Foreman.Kit.Tests.Platform {
    public class UiChromeTests {
        private static Func<string, string?> Env(params (string Key, string Value)[] vars) => k => vars.FirstOrDefault(v => v.Key == k).Value;

        [Theory]
        [InlineData(new[] { "--chrome", "kde" }, UiChrome.Kde)]
        [InlineData(new[] { "--chrome=gnome" }, UiChrome.Gnome)]
        public void SwitchBeatsVariableAndHost(string[] args, UiChrome expected) =>
            Assert.Equal(expected, Chrome.Resolve(args, Env(("FOREMAN_CHROME", expected == UiChrome.Kde ? "gnome" : "kde")), isMacOs: true));

        [Fact]
        public void VariableIsCaseInsensitiveAndBeatsHost() =>
            Assert.Equal(UiChrome.Gnome, Chrome.Resolve([], Env(("FOREMAN_CHROME", "GNOME")), isMacOs: true));

        [Fact]
        public void MacHostWithNoOverrideIsMac() {
            Assert.Equal(UiChrome.Mac, Chrome.Resolve([], Env(), isMacOs: true));
            using var _ = Chrome.UseOverride(UiChrome.Mac, hostIsMac: true);
            Assert.False(Chrome.IsPreview);
        }

        [Fact]
        public void InvalidValuesAreIgnoredAndLoggedOnce() {
            var lines = new List<string>();
            Assert.Equal(UiChrome.Mac, Chrome.Resolve(["--chrome", "classic"], Env(("FOREMAN_CHROME", "windows")), true, lines.Add));
            Assert.Equal(["Ignoring chrome override 'classic'.", "Ignoring chrome override 'windows'."], lines);
        }

        [Theory]
        [InlineData("KDE", UiChrome.Kde)]
        [InlineData("XFCE", UiChrome.Kde)]
        [InlineData("X-Cinnamon", UiChrome.Kde)]
        [InlineData("", UiChrome.Kde)]
        [InlineData(null, UiChrome.Kde)]
        [InlineData("GNOME", UiChrome.Gnome)]
        [InlineData("ubuntu:GNOME", UiChrome.Gnome)]
        [InlineData("Budgie:GNOME", UiChrome.Gnome)]
        [InlineData("Pantheon", UiChrome.Gnome)]
        [InlineData("Unity", UiChrome.Gnome)]
        public void DesktopTable(string? desktop, UiChrome expected) =>
            Assert.Equal(expected, Chrome.Resolve([], k => k == "XDG_CURRENT_DESKTOP" ? desktop : null, isMacOs: false));

        [Fact]
        public void PreviewOverride() {
            using (Chrome.UseOverride(UiChrome.Kde, hostIsMac: true)) {
                Assert.Equal(UiChrome.Kde, Chrome.Current);
                Assert.True(Chrome.HostIsMac);
                Assert.True(Chrome.IsPreview);
            }
            Assert.False(Chrome.IsPreview);
        }

        [Fact]
        public void BareCurrentOnAMacHostIsMac() {
            Assert.SkipUnless(OperatingSystem.IsMacOS() && Environment.GetEnvironmentVariable("FOREMAN_CHROME") is null, "A bare Current is the Mac chrome only on a Mac with no chrome override.");
            Assert.Equal(UiChrome.Mac, Chrome.Current);
            Assert.True(Chrome.HostIsMac);
        }

        [Fact]
        public void OverrideRestoresThePreviousOverride() {
            using var outer = Chrome.UseOverride(UiChrome.Gnome, hostIsMac: false);
            using (Chrome.UseOverride(UiChrome.Kde, hostIsMac: true))
                Assert.Equal(UiChrome.Kde, Chrome.Current);
            Assert.Equal(UiChrome.Gnome, Chrome.Current);
            Assert.False(Chrome.HostIsMac);
        }

        [Fact]
        public void Traits() {
            Assert.Equal([ButtonRowOrder.Mac, ButtonRowOrder.AffirmativeFirst, ButtonRowOrder.CancelFirst], new[] { UiChrome.Mac, UiChrome.Kde, UiChrome.Gnome }.Select(c => c.ButtonOrder()));
            Assert.Equal(["Settings", "Settings", "Preferences"], new[] { UiChrome.Mac, UiChrome.Kde, UiChrome.Gnome }.Select(c => c.SettingsWord()));
            Assert.True(UiChrome.Gnome.UsesHeaderBar());
            Assert.False(UiChrome.Kde.UsesHeaderBar());
            Assert.False(UiChrome.Mac.UsesHeaderBar());
            Assert.True(UiChrome.Kde.UsesInWindowMenuBar());
            Assert.False(UiChrome.Gnome.UsesInWindowMenuBar());
            Assert.False(UiChrome.Mac.UsesInWindowMenuBar());
            Assert.False(UiChrome.Mac.UsesAccessKeys());
            Assert.True(UiChrome.Kde.UsesAccessKeys());
            Assert.True(UiChrome.Gnome.UsesAccessKeys());
            Assert.Equal([ShortcutTextStyle.MacGlyphs, ShortcutTextStyle.Qt, ShortcutTextStyle.Gtk], new[] { UiChrome.Mac, UiChrome.Kde, UiChrome.Gnome }.Select(c => c.ShortcutText()));
            Assert.Equal([KeyModifiers.Meta, KeyModifiers.Control, KeyModifiers.Control], new[] { UiChrome.Mac, UiChrome.Kde, UiChrome.Gnome }.Select(c => c.PrimaryModifier()));
            Assert.Equal(new KeyGesture(Key.Back, KeyModifiers.Meta), UiChrome.Mac.ConfirmDestructiveChord());
            Assert.Null(UiChrome.Kde.ConfirmDestructiveChord());
            Assert.Null(UiChrome.Gnome.ConfirmDestructiveChord());
        }
    }
}
