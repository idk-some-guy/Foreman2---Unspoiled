using Avalonia.Headless.XUnit;
using Foreman.App.Canvas.Elements;
using Foreman.App.Tests.support;
using Foreman.App.Views.Sheets;
using Foreman.Kit.Platform;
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
        [InlineData(UiChrome.Mac, true)]
        [InlineData(UiChrome.Kde, true)]
        public void MacHost_KeepsTodaysNames(UiChrome chrome, bool hostIsMac) {
            using var _ = Chrome.UseOverride(chrome, hostIsMac);

            Assert.Equal("Segoe UI", AnnotationFontResolver.FamilyFor("Segoe UI"));
            Assert.Equal("Courier New", AnnotationFontResolver.FamilyFor("Courier New"));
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
