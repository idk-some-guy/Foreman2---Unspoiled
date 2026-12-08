using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Foreman.App.Canvas.Elements;
using Foreman.App.Menus;
using Foreman.App.Tests.support;
using Foreman.Kit.Platform;
using Foreman.Models;
using System;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public sealed class MenuRefreshTests : IDisposable {
        private ShellFixture? shell;
        private IDisposable? chrome;
        private LibraryFixture? library;

        public void Dispose() {
            library?.Dispose();
            shell?.Dispose();
            chrome?.Dispose();
            MacPins.CloseAll();
        }

        private MainWindow Open(UiChrome which) {
            chrome = Chrome.UseOverride(which, false);
            shell = ShellFixture.Open();
            return shell.Window;
        }

        private static void RaiseOpening(NativeMenu menu) =>
            typeof(NativeMenu).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                .Single(m => m.Name.EndsWith("RaiseOpening", StringComparison.Ordinal)).Invoke(menu, null);

        private static CommandMenuItem Find(NativeMenu menu, MenuCommand id, object? parameter = null) =>
            MenuText.All(menu).OfType<CommandMenuItem>().First(i => i.Id == id && Equals(i.Parameter, parameter));

        private static LinkElement CreateALink(MainWindow window) {
            var editor = window.GraphCanvas.Viewer.Session.Editor;
            var pair = new ItemQualityPair(window.DataCache!.Items["iron-plate"], window.DataCache.DefaultQuality!);
            var supplier = editor.CreateSupplierNode(pair, new System.Drawing.Point(0, 0));
            var consumer = editor.CreateConsumerNode(pair, new System.Drawing.Point(0, 300));
            editor.CreateLink(supplier, consumer, pair);
            return window.GraphCanvas.LinkElements.Single();
        }

                [AvaloniaFact]
        public void KdeLinkRoutingEnablesWhenALinkIsSelected() {
            MainWindow window = Open(UiChrome.Kde);
            Assert.False(Find(window.Menus.MenuBar!, MenuCommand.LinkRouting, LinkRoutingAction.Rounded).IsEnabled);

            LinkElement link = CreateALink(window);
            int before = window.LinkRoutingRefreshes;
            window.GraphCanvas.Viewer.SelectLink(link, additive: false);

            Assert.Equal(1, window.LinkRoutingRefreshes - before);
            Assert.True(Find(window.Menus.MenuBar!, MenuCommand.LinkRouting, LinkRoutingAction.Rounded).IsEnabled);
            Assert.True(Find(window.Menus.MainMenu!, MenuCommand.LinkRouting, LinkRoutingAction.Orthogonal).IsEnabled);
        }

        [AvaloniaFact]
        public void KdeOpeningTheFileMenuRebuildsTheRecentGraphs() {
            MainWindow window = Open(UiChrome.Kde);
            library = new LibraryFixture();
            library.Store.Create("iron_gears", "Factorio 2.0 Vanilla", "{}", 3, null, library.Clock.GetUtcNow().UtcDateTime);
            window.Library = library.Service;
            NativeMenu file = MenuText.Submenu(window.Menus.MenuBar!, "_File");
            Assert.DoesNotContain(MenuText.All(file), i => i.Header == "iron__gears");

            RaiseOpening(file);

            Assert.Contains(MenuText.All(file), i => i.Header == "iron__gears");
        }

        [AvaloniaFact]
        public void GnomeOpeningTheLoadMenuRebuildsTheRecentGraphs() {
            MainWindow window = Open(UiChrome.Gnome);
            library = new LibraryFixture();
            library.Store.Create("copper", "Factorio 2.0 Vanilla", "{}", 3, null, library.Clock.GetUtcNow().UtcDateTime);
            window.Library = library.Service;
            Assert.Equal(1, MenuText.All(window.Menus.LoadMenu!).Count(i => i.Header == "Clear Recent Graphs"));
            Assert.DoesNotContain(MenuText.All(window.Menus.LoadMenu!), i => i.Header == "copper");

            RaiseOpening(window.Menus.LoadMenu!);

            Assert.Contains(MenuText.All(window.Menus.LoadMenu!), i => i.Header == "copper");
        }

        [AvaloniaFact]
        public void GnomeOpeningTheMainMenuRefreshesPresetComparator() {
            MainWindow window = Open(UiChrome.Gnome);
            CommandMenuItem item = Find(window.Menus.MainMenu!, MenuCommand.PresetComparator);
            int changed = 0;
            item.Command!.CanExecuteChanged += (_, _) => changed++;

            RaiseOpening(window.Menus.MainMenu!);

            Assert.Equal(1, changed);
        }
    }
}
