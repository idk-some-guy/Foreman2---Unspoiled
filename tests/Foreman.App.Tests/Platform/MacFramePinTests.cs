using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Foreman.App.Services;
using Foreman.App.Tests.support;
using Foreman.App.Views;
using Foreman.App.Views.Research;
using Foreman.App.Views.Sheets;
using Foreman.Kit.Composites;
using System;
using System.Globalization;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public sealed class MacFramePinTests : IDisposable {
        public void Dispose() => MacPins.CloseAll();

        public static readonly Type[] AllWindowTypes = [typeof(MainWindow), typeof(WelcomeWindow), typeof(AboutWindow), typeof(AddBrowserWindow),
            typeof(DataLoadWindow), typeof(GraphSummaryWindow), typeof(PresetComparatorWindow), typeof(SettingsWindow), typeof(ResearchWindow), typeof(GalleryWindow)];

        [Fact]
        public void EveryWindowTypeIsListed() =>
            Assert.Equal(AllWindowTypes.OrderBy(t => t.Name), typeof(MainWindow).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Window)) && !t.IsAbstract).OrderBy(t => t.Name));

        [AvaloniaFact]
        public void MacWindowsCarryNoChromeClasses() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            foreach (Window window in AllWindowTypes.Select(MacPins.Create))
                Assert.DoesNotContain(window.Classes, c => c.StartsWith("platform-", StringComparison.Ordinal) || c.StartsWith("chrome-", StringComparison.Ordinal) || c.StartsWith("host-", StringComparison.Ordinal));
        }

        [AvaloniaFact]
        public void MacMainWindowFrame() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            MainWindow window = MacPins.OpenMainWindow();
            Assert.True(window.ExtendClientAreaToDecorationsHint);
            Assert.Equal(52, window.ExtendClientAreaTitleBarHeightHint);
            Assert.Equal((900d, 600d), (window.MinWidth, window.MinHeight));
            var inset = (IValueConverter)typeof(MainWindow).Assembly.GetTypes().Single(t => t.Name == "TrafficLightInsetConverter").GetField("Instance")!.GetValue(null)!;
            Assert.Equal(new Thickness(78, 0, 0, 0), inset.Convert(new Thickness(0, 28, 0, 0), typeof(Thickness), null, CultureInfo.InvariantCulture));
        }

        [AvaloniaFact]
        public void MacResearchWindowFrame() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            ResearchWindow window = MacPins.Track(new ResearchWindow());
            Assert.Equal((620d, 600d, 520d, 460d), (window.Width, window.Height, window.MinWidth, window.MinHeight));
            Assert.Contains(window.GetLogicalDescendants().OfType<Control>(), c => c.Height == 38);
        }

        [AvaloniaTheory]
        [InlineData(typeof(AboutWindow), 280d, double.NaN, 0d, 0d, false)]
        [InlineData(typeof(AddBrowserWindow), 760d, 520d, 760d, 520d, true)]
        [InlineData(typeof(PresetComparatorWindow), 1000d, 700d, 720d, 480d, true)]
        [InlineData(typeof(GraphSummaryWindow), 780d, 560d, 700d, 560d, true)]
        [InlineData(typeof(DataLoadWindow), 420d, 110d, 0d, 0d, false)]
        [InlineData(typeof(SettingsWindow), 520d, 480d, 520d, 480d, false)]
        public void MacSecondaryFrames(Type type, double width, double height, double minWidth, double minHeight, bool canResize) {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            Window window = MacPins.Create(type);
            Assert.Equal((width, height, minWidth, minHeight, canResize), (window.Width, window.Height, window.MinWidth, window.MinHeight, window.CanResize));
        }

        [AvaloniaFact]
        public void MacWelcomeFrame() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            WelcomeWindow window = MacPins.OpenWelcome();
            Assert.Equal((660d, 420d), (window.MinWidth, window.MinHeight));
            Assert.Equal((660d, 420d), (window.ClientSize.Width, window.ClientSize.Height));
        }

        [AvaloniaFact]
        public void MacSheetPlacement() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            PresetImportSheet sheet = MacPins.AnySheet();
            var (window, host, _) = SheetFixture.Present(sheet);
            MacPins.Track(window);
            Border panel = SheetFixture.PanelOf(host, sheet);
            Assert.Equal((HorizontalAlignment.Center, VerticalAlignment.Top), (panel.HorizontalAlignment, panel.VerticalAlignment));
            Assert.Equal(new CornerRadius(0, 0, 10, 10), panel.CornerRadius);
            Assert.Equal(new Thickness(1, 0, 1, 1), panel.BorderThickness);
            Assert.Equal(0d, SheetFixture.FrameOf(host, sheet).TopInset);
        }
    }
}
