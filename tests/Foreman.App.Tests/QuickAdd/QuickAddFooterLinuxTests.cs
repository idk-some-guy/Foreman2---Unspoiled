using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Canvas;
using Foreman.App.Services;
using Foreman.App.Tests.support;
using Foreman.App.ViewModels;
using Foreman.App.Views.QuickAdd;
using Foreman.Kit.Composites;
using Foreman.Kit.Platform;
using Foreman.Models;
using Foreman.Models.Networks;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using DrawingPoint = System.Drawing.Point;

namespace Foreman.App.Tests.QuickAdd {
    public sealed class QuickAddFooterLinuxTests {
        private static (QuickAddPalette Palette, Window Window) Open() {
            CatalogFixture fx = CatalogFixture.WithItemsAndRecipes(items: ["Iron Plate"], recipes: ["Iron Plate"]);
            var vm = new QuickAddViewModel(new AddCatalog(fx.Cache, new AppSettings()), new AddRequest(new DrawingPoint(0, 0), AddScope.All, SeedText: "iron"), null, _ => null);
            var palette = new QuickAddPalette { DataContext = vm };
            var window = new Window { Content = palette, Width = 600, Height = 400 };
            window.Show();
            palette.FocusInitialControl();
            Dispatcher.UIThread.RunJobs();
            return (palette, window);
        }

        private static PalettePanel Panel(QuickAddPalette palette) => palette.GetVisualDescendants().OfType<PalettePanel>().Single();

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void TheLinuxFooterReadsEnterAltEnterCtrlEnterAndEsc(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            (QuickAddPalette palette, Window window) = Open();

            PaletteFooterHint[] hints = [.. Panel(palette).FooterHints];

            Assert.Equal(
                [("Enter", "Enter", "Place"), ("Alt+Enter", "Alt Enter", "Place, stay open"), ("Ctrl+Enter", "Control Enter", "Browse…"), ("Esc", "Escape", "Close")],
                hints.Select(h => (h.KeyText, h.KeyAccessibleName, h.Description)));
            Assert.Equal("Enter Place · Alt+Enter Place, stay open · Ctrl+Enter Browse… · Esc Close", string.Join(" · ", hints.Select(h => h.KeyText + " " + h.Description)));
            window.Close();
        }

        [AvaloniaFact]
        public void TheMacFooterKeepsItsGlyphs() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            (QuickAddPalette palette, Window window) = Open();

            Assert.Equal(
                [("↵", "Return", "Place"), ("⌥↵", "Option Return", "Place, stay open"), ("⌘↵", "Command Return", "Browse…"), ("esc", "Escape", "Close")],
                Panel(palette).FooterHints.Select(h => (h.KeyText, h.KeyAccessibleName, h.Description)));
            window.Close();
        }

        private static List<string> BrowseOn(QuickAddPalette palette, KeyModifiers modifiers) {
            var browsed = new List<string>();
            palette.BrowseRequested += (_, query) => browsed.Add(query);
            CanvasKeys.KeyDownOn(palette.Search, Key.Enter, modifiers);
            return browsed;
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void ControlEnterBrowsesOnLinuxAndMetaEnterDoesNot(UiChrome chrome) {
            using var scope = ChromeScope.Open(chrome);
            (QuickAddPalette palette, Window window) = Open();

            Assert.Equal(["iron"], BrowseOn(palette, KeyModifiers.Control));
            Assert.Empty(BrowseOn(palette, KeyModifiers.Meta));
            window.Close();
        }

        [AvaloniaFact]
        public void CommandEnterBrowsesOnTheMacAndControlEnterDoesNot() {
            using var scope = ChromeScope.Open(UiChrome.Mac, hostIsMac: true);
            (QuickAddPalette palette, Window window) = Open();

            Assert.Equal(["iron"], BrowseOn(palette, KeyModifiers.Meta));
            Assert.Empty(BrowseOn(palette, KeyModifiers.Control));
            window.Close();
        }

        private static (string? Label, string? Kind, bool Selected)[] RowSnapshot(string query) {
            using NetworkRig rig = NetworkRig.CreateWithRocketLift();
            Network main = rig.Train("Main");
            Network air = rig.Bots("Air");
            rig.Node(main, new DrawingPoint(0, 0));
            rig.Node(air, new DrawingPoint(300, 0));
            rig.Control.ShowQuickAdd(new AddRequest(new DrawingPoint(300, 200), AddScope.All));
            QuickAddPalette palette = rig.Control.OpenPalette!;
            ((QuickAddViewModel)palette.DataContext!).Query = query;
            Dispatcher.UIThread.RunJobs();
            return [.. palette.GetVisualDescendants().OfType<PaletteRow>().Select(r => (r.Label, r.Kind, r.IsSelected))];
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, "network")]
        [InlineData(UiChrome.Gnome, "network")]
        [InlineData(UiChrome.Kde, "train")]
        [InlineData(UiChrome.Gnome, "robot")]
        [InlineData(UiChrome.Kde, "silo")]
        [InlineData(UiChrome.Gnome, "silo")]
        public void TheNetworkNewNetworkAndSiloRowsMatchTheMac(UiChrome chrome, string query) {
            (string? Label, string? Kind, bool Selected)[] mac;
            using (ChromeScope.Open(UiChrome.Mac, hostIsMac: true))
                mac = RowSnapshot(query);
            using var scope = ChromeScope.Open(chrome);

            (string? Label, string? Kind, bool Selected)[] linux = RowSnapshot(query);

            Assert.NotEmpty(mac);
            Assert.Equal(mac, linux);
        }
            [AvaloniaTheory]
        [InlineData(UiChrome.Mac, true)]
        [InlineData(UiChrome.Kde, false)]
        [InlineData(UiChrome.Gnome, false)]
        public void TheNetworkRowsReadTheSameLiteralValuesOnEveryChrome(UiChrome chrome, bool hostIsMac) {
            using var scope = ChromeScope.Open(chrome, hostIsMac);

            (string? Label, string? Kind, bool Selected)[] rows = RowSnapshot("network");

            Assert.Equal([
                ("Air", "Bot network · 1 node", true),
                ("Main", "Train network · 1 node", false),
                ("New Bot Network", "Bot network", false),
                ("New Train Network", "Train network", false),
            ], rows);
        }
    }
}
