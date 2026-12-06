using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Canvas;
using Foreman.App.Services;
using Foreman.App.Tests.support;
using Foreman.App.ViewModels;
using Foreman.App.Views;
using Foreman.App.Views.QuickAdd;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.DataCaching;
using Foreman.Models;
using Foreman.Models.Research;
using System;
using System.IO;
using System.Linq;
using Xunit;
using AvaloniaWindow = Avalonia.Controls.Window;
using DrawingPoint = System.Drawing.Point;

namespace Foreman.App.Tests.Platform {
    public sealed class MacChordTextPinTests : IDisposable {
        public void Dispose() => MacPins.CloseAll();

        private static ToolbarItem Item(MainWindow window, string name) =>
            window.Toolbar.Groups.SelectMany(g => g.Items).Single(i => i.Name == name);

        [AvaloniaFact]
        public void MacToolbarAcceleratorsUseTheCommandGlyph() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            MainWindow window = MacPins.OpenMainWindow();
            Assert.Equal("⌘S", AutomationProperties.GetAcceleratorKey(Item(window, "SaveButton")));
            Assert.Equal("⌘N", AutomationProperties.GetAcceleratorKey(Item(window, "NewGraphButton")));
            Assert.Equal("⌘O", AutomationProperties.GetAcceleratorKey(Item(window, "LoadGraphButton")));
        }

        [AvaloniaFact]
        public void MacSyncTooltipsNameTheChord() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            MainWindow window = MacPins.OpenMainWindow();
            ToolbarItem sync = Item(window, "SyncResearchButton");
            Assert.Equal("Sync research from a save (⌘R)", ToolTip.GetTip(sync));

            string folder = Path.Combine(Path.GetTempPath(), "mac-pins-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try {
                string path = Path.Combine(folder, "Megabase.zip");
                File.WriteAllBytes(path, []);
                window.GraphCanvas.Viewer.Graph.Research = ResearchStateMapper.FromSave(new SaveFileInfo { TicksPlayed = 100 }, path, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
                Assert.Equal("Sync research from “Megabase” (⌘R)", ToolTip.GetTip(sync));
                Assert.Equal("⌘R", AutomationProperties.GetAcceleratorKey(sync));
            } finally {
                Directory.Delete(folder, true);
            }
        }

        [AvaloniaFact]
        public void MacSettingsPaneTooltipNamesTheChord() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            AvaloniaWindow window = MacPins.Create(typeof(SettingsWindow));
            window.Show();
            Dispatcher.UIThread.RunJobs();
            TabStripItem first = window.GetVisualDescendants().OfType<TabStrip>().Single().Items.OfType<TabStripItem>().First();
            Assert.Equal("Presets — ⌘1", first.ToolTip);
        }

        [AvaloniaFact]
        public void MacWelcomeCaptionsUseTheCommandGlyph() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            WelcomeWindow window = MacPins.OpenWelcome();
            string[] captions = [.. window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").Where(t => t.StartsWith('⌘'))];
            Assert.Equal(["⌘N", "⌘O"], captions);
        }

        [AvaloniaFact]
        public void MacQuickAddFooterNamesCommandReturn() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            CatalogFixture fx = CatalogFixture.WithItemsAndRecipes(items: ["Iron Plate"], recipes: ["Iron Plate"]);
            var vm = new QuickAddViewModel(new AddCatalog(fx.Cache, new AppSettings()), new AddRequest(new DrawingPoint(0, 0), AddScope.All, SeedText: ""), null, _ => null);
            var palette = new QuickAddPalette { DataContext = vm };
            AvaloniaWindow window = MacPins.Track(new AvaloniaWindow { Content = palette, Width = 600, Height = 400 });
            window.Show();
            Dispatcher.UIThread.RunJobs();
            PalettePanel panel = palette.GetVisualDescendants().OfType<PalettePanel>().Single();
            PaletteFooterHint hint = panel.FooterHints.Single(h => h.Description == "Browse…");
            Assert.Equal(("⌘↵", "Command Return"), (hint.KeyText, hint.KeyAccessibleName));
        }

        [AvaloniaFact]
        public void MacZoomReadoutNamesActualSize() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            MainWindow window = MacPins.OpenMainWindow();
            Assert.Contains(window.Toolbar.ZoomStepper.GetVisualDescendants().OfType<Control>(), c => ToolTip.GetTip(c) as string == "Actual Size (⌘0)");
        }
    }
}
