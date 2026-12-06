using Avalonia.Headless.XUnit;
using Foreman.App.Canvas.Elements;
using Foreman.App.Tests.support;
using Foreman.App.Views.Sheets;
using Foreman.Kit.Platform;
using SkiaSharp;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Canvas {
    public sealed class AnnotationFontLinuxTests {
        [AvaloniaTheory]
        [InlineData("Segoe UI", "sans-serif")]
        [InlineData("Helvetica Neue", "sans-serif")]
        [InlineData("Times New Roman", "serif")]
        [InlineData("Courier New", "monospace")]
        [InlineData("Sans Serif", "sans-serif")]
        [InlineData("Serif", "serif")]
        [InlineData("Monospace", "monospace")]
        [InlineData("Inter", "Inter")]
        public void LinuxHost_MapsTheWindowsAndMacNamesToFontconfigGenerics(string stored, string expected) {
            using var _ = Chrome.UseOverride(UiChrome.Kde, hostIsMac: false);

            Assert.Equal(expected, AnnotationFontResolver.FamilyFor(stored));
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Mac)]
        [InlineData(UiChrome.Kde)]
        public void MacHost_KeepsTodaysNames(UiChrome chrome) {
            using var _ = Chrome.UseOverride(chrome, hostIsMac: true);

            Assert.Equal("Segoe UI", AnnotationFontResolver.FamilyFor("Segoe UI"));
            Assert.Equal("Courier New", AnnotationFontResolver.FamilyFor("Courier New"));
        }

        [AvaloniaFact]
        public void LinuxHost_InterResolvesToTheEmbeddedFont() {
            using var _ = Chrome.UseOverride(UiChrome.Kde, hostIsMac: false);

            Assert.Equal("Inter", AnnotationFontResolver.Resolve("Inter", SKFontStyle.Normal).FamilyName);
            SKTypeface bold = AnnotationFontResolver.Resolve("Inter", SKFontStyle.Bold);
            Assert.Equal("Inter", bold.FamilyName);
            Assert.True(bold.FontWeight >= 600);
        }

        [AvaloniaFact]
        public void LinuxHost_DisposingAnInterTypefaceLeavesTheNextRequestUsable() {
            using var _ = Chrome.UseOverride(UiChrome.Kde, hostIsMac: false);

            AnnotationFontResolver.Resolve("Inter", SKFontStyle.Normal).Dispose();
            SKTypeface again = AnnotationFontResolver.Resolve("Inter", SKFontStyle.Normal);

            Assert.Equal("Inter", again.FamilyName);
            Assert.True(again.GlyphCount > 0);
        }

        [AvaloniaFact]
        public void MacHost_AskingForInterTakesTheSystemPath() {
            using var _ = Chrome.UseOverride(UiChrome.Mac, hostIsMac: true);
            bool installed = SKFontManager.Default.FontFamilies.Any(f => f.Equals("Inter", System.StringComparison.OrdinalIgnoreCase));
            string expected = installed ? "Inter" : SKTypeface.FromFamilyName(null, SKFontStyle.Normal).FamilyName;

            Assert.Equal(expected, AnnotationFontResolver.Resolve("Inter", SKFontStyle.Normal).FamilyName);
        }

        [AvaloniaTheory]
        [InlineData("Segoe UI")]
        [InlineData("Times New Roman")]
        [InlineData("Courier New")]
        [InlineData("Monospace")]
        public void LinuxHost_MappedFamiliesStillResolve(string stored) {
            using var _ = Chrome.UseOverride(UiChrome.Kde, hostIsMac: false);

            Assert.NotNull(AnnotationFontResolver.Resolve(stored, SKFontStyle.Normal));
        }

        [AvaloniaFact]
        public void LinuxHost_TextPropertiesOffersTheGenericFamiliesAndKeepsAStoredName() {
            using var scope = ChromeScope.Open(UiChrome.Gnome);
            var element = new TextAnnotationElement(new System.Drawing.Point(0, 0)) { FontFamily = "Segoe UI" };

            var sheet = new TextPropertiesSheet(element);

            Assert.Equal(["Sans Serif", "Serif", "Monospace", "Inter", "Segoe UI"], sheet.FontPopUpControl.Items);
            Assert.Equal("Segoe UI", sheet.FontPopUpControl.SelectedItem);
            Assert.Equal("Segoe UI", element.FontFamily);
        }

        [AvaloniaFact]
        public void LinuxHost_PickingAGenericStoresItsNameAsWritten() {
            using var scope = ChromeScope.Open(UiChrome.Kde);
            var element = new TextAnnotationElement(new System.Drawing.Point(0, 0)) { FontFamily = "Segoe UI" };
            var sheet = new TextPropertiesSheet(element);

            sheet.FontPopUpControl.SelectedItem = "Monospace";

            Assert.Equal("Monospace", element.FontFamily);
        }

        [AvaloniaFact]
        public void MacHostPreview_KeepsTodaysList() {
            using var scope = ChromeScope.Open(UiChrome.Kde, hostIsMac: true);
            var sheet = new TextPropertiesSheet(new TextAnnotationElement(new System.Drawing.Point(0, 0)) { FontFamily = "Menlo" });

            Assert.Equal(["Segoe UI", "Helvetica Neue", "Arial", "Times New Roman", "Courier New", "Menlo"], sheet.FontPopUpControl.Items);
        }
    }
}
