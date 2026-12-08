using Avalonia.Controls;
using Foreman.App.Menus;
using Foreman.App.Platform.Linux;
using Foreman.App.Tests.support;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public class KdeMenuModelTests {
        private const UiChrome Kde = UiChrome.Kde;

        private static NativeMenu KdeMenu(bool hasStoredSave = true, Func<MenuCommand, ICommand?>? resolve = null) =>
            KdeMenuModel.Build(resolve ?? StubCommands.Resolve, new NativeMenu { Items = { new NativeMenuItem("Clear Recent Graphs") } }, hasStoredSave);

        private static string[] Items(NativeMenu menu, string header) => MenuText.Items(menu, header, Kde);

        private sealed class OffCommand : ICommand {
            public event EventHandler? CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object? parameter) => false;
            public void Execute(object? parameter) { }
        }

        [Fact]
        public void TopLevelHeaders() =>
            Assert.Equal(["_File", "_Edit", "_View", "_Tools", "_Settings", "_Help"], KdeMenu().Items.OfType<NativeMenuItem>().Select(i => i.Header));

        [Fact]
        public void FileMenu() => Assert.Equal([
            "_New Graph|Ctrl+N", "_Open…|Ctrl+O", "Open _Recent ▸|", "—", "_Save|Ctrl+S", "_Duplicate|Ctrl+Shift+S", "Rena_me…|", "Re_vert To ▸|", "—",
            "S_ync Research|Ctrl+R", "Sync Research From _Another Save…|Ctrl+Shift+R", "—", "_Import Graph…|", "Export as ._fjson…|", "Export Ima_ge…|Ctrl+Shift+E", "—",
            "_Welcome to Foreman|Ctrl+Shift+1", "—", "_Close|Ctrl+W", "_Quit|Ctrl+Q"], Items(KdeMenu(hasStoredSave: true), "_File"));

        [Fact]
        public void SyncReadsWithEllipsisWithNoStoredSave() => Assert.Contains("S_ync Research…|Ctrl+R", Items(KdeMenu(hasStoredSave: false), "_File"));

        [Fact]
        public void RevertToHoldsTwoItems() {
            NativeMenu file = MenuText.Submenu(KdeMenu(), "_File");
            NativeMenu revert = file.Items.OfType<NativeMenuItem>().Single(i => i.Header == "Re_vert To").Menu!;
            Assert.Equal(["_Last Saved Version|", "—", "_Browse Versions…|"], MenuText.Lines(revert, Kde));
        }

        [Fact]
        public void EditMenu() => Assert.Equal([
            "Undo|Ctrl+Z", "Redo|Ctrl+Shift+Z", "—", "Cu_t|", "_Copy|", "_Paste|", "_Delete|", "—",
            "Select _All|Ctrl+A", "Dese_lect All|Ctrl+Shift+A", "—",
            "_Find Node…|Ctrl+F", "Find _Next|F3", "Find Pre_vious|Shift+F3", "Select Next Node|Tab", "Select Previous Node|Shift+Tab"], Items(KdeMenu(), "_Edit"));

        [Fact]
        public void UndoAndRedoAreDisabledPlaceholders() {
            NativeMenu edit = MenuText.Submenu(KdeMenu(), "_Edit");
            Assert.All(edit.Items.OfType<NativeMenuItem>().Take(2), i => Assert.False(i.IsEnabled));
        }

        [Fact]
        public void ViewMenu() => Assert.Equal([
            "Zoom _In|Ctrl++", "Zoom _Out|Ctrl+-", "_Actual Size|Ctrl+0", "_Fit to Graph|Ctrl+Shift+0", "—",
            "[x] Show _Gridlines|Ctrl+Shift+L", "Mi_nor Gridlines ▸|", "Ma_jor Gridlines ▸|", "_Rate Unit ▸|", "Link Ro_uting ▸|", "[x] I_con View|",
            "[x] Show _Logistics|Ctrl+Shift+B", "[x] _Pause All Calculations|Ctrl+Shift+P", "Show Solve _Error|", "—",
            "[x] Show In_spector|F9", "[x] Pin Inspec_tor|Shift+F9", "Show Net_works|Ctrl+Shift+N", "—", "Full Screen Mo_de|Ctrl+Shift+F"], Items(KdeMenu(), "_View"));

        private static readonly string[] Gridlines = ["None", "1", "2", "4", "8", "16", "32", "64", "128", "256", "512", "1024"];
        private static readonly string[] RateUnits = ["1 sec", "1 min", "5 min", "10 min", "30 min", "1 hour"];

        [Fact]
        public void ViewSubmenusCarryTheirOptions() {
            NativeMenu view = MenuText.Submenu(KdeMenu(), "_View");
            NativeMenuItem Parent(string header) => view.Items.OfType<NativeMenuItem>().Single(i => i.Header == header);
            Assert.Equal(Gridlines, Parent("Mi_nor Gridlines").Menu!.Items.OfType<NativeMenuItem>().Select(i => i.Header));
            Assert.Equal(Gridlines, Parent("Ma_jor Gridlines").Menu!.Items.OfType<NativeMenuItem>().Select(i => i.Header));
            Assert.Equal(RateUnits, Parent("_Rate Unit").Menu!.Items.OfType<NativeMenuItem>().Select(i => i.Header));
            Assert.Equal(["Rounded|", "Orthogonal|", "—", "Clear Waypoints|"], MenuText.Lines(Parent("Link Ro_uting").Menu!, Kde));
            Assert.All(Parent("Mi_nor Gridlines").Menu!.Items.OfType<CommandMenuItem>(), i => Assert.Equal(MenuItemToggleType.Radio, i.ToggleType));
            Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11], Parent("Mi_nor Gridlines").Menu!.Items.OfType<CommandMenuItem>().Select(i => (int)i.Parameter!));
        }

        [Fact]
        public void ToolsMenu() => Assert.Equal(["_Preset Comparator|", "_Research|Ctrl+Shift+T"], Items(KdeMenu(), "_Tools"));

        [Fact]
        public void SettingsMenu() => Assert.Equal(
            ["[x] Show _Menubar|Ctrl+M", "[x] Show _Toolbar|", "—", "_Configure Foreman 2…|Ctrl+Shift+,"], Items(KdeMenu(), "_Settings"));

        [Fact]
        public void HelpMenu() => Assert.Equal([
            "Foreman 2 _Handbook|F1", "_Keyboard Shortcuts|", "—", "Foreman 2 on _GitHub|", "_Report Bug…|", "—", "_About Foreman 2|"], Items(KdeMenu(), "_Help"));

        [Fact]
        public void AccessKeysAreUniquePerMenu() {
            static IEnumerable<NativeMenu> Menus(NativeMenu menu) {
                yield return menu;
                foreach (NativeMenu nested in menu.Items.OfType<NativeMenuItem>().Where(i => i.Menu is not null).SelectMany(i => Menus(i.Menu!)))
                    yield return nested;
            }
            foreach (NativeMenu menu in Menus(KdeMenu())) {
                char[] keys = [.. menu.Items.OfType<NativeMenuItem>().Where(i => i is not NativeMenuItemSeparator && i.Header!.Contains('_'))
                    .Select(i => char.ToLowerInvariant(i.Header![i.Header.IndexOf('_') + 1]))];
                Assert.Equal(keys.Length, keys.Distinct().Count());
            }
        }

        [Fact]
        public void NoItemHasAnIcon() => Assert.All(MenuText.All(KdeMenu()), i => Assert.Null(i.Icon));

        [Fact]
        public void ItemsCarryTheResolvedCommand() {
            NativeMenuItem save = MenuText.Submenu(KdeMenu(), "_File").Items.OfType<NativeMenuItem>().Single(i => i.Header == "_Save");
            Assert.Same(StubCommands.For(MenuCommand.Save), save.Command);
        }

        [Fact]
        public void SyncItemsDisableWhileSyncing() {
            NativeMenu menu = KdeMenu(resolve: c => c is MenuCommand.SyncResearch or MenuCommand.SyncResearchFromAnotherSave ? new OffCommand() : StubCommands.For(c));
            NativeMenu file = MenuText.Submenu(menu, "_File");
            Assert.False(file.Items.OfType<NativeMenuItem>().Single(i => i.Header == "S_ync Research").IsEnabled);
            Assert.False(file.Items.OfType<NativeMenuItem>().Single(i => i.Header == "Sync Research From _Another Save…").IsEnabled);
            Assert.True(file.Items.OfType<NativeMenuItem>().Single(i => i.Header == "_Save").IsEnabled);
        }

        [Fact]
        public void ShowLogisticsDisabledWithoutBeltData() {
            NativeMenu menu = KdeMenu(resolve: c => c == MenuCommand.ShowLogistics ? new OffCommand() : StubCommands.For(c));
            NativeMenuItem item = MenuText.Submenu(menu, "_View").Items.OfType<NativeMenuItem>().Single(i => i.Header == "Show _Logistics");
            Assert.False(item.IsEnabled);
            Assert.True(item.IsVisible);
        }

        [Fact]
        public void RecentGraphNameKeepsItsUnderscore() {
            using var library = new LibraryFixture();
            library.Store.Create("iron_gears", "Factorio 2.0 Vanilla", "{}", 3, null, library.Clock.GetUtcNow().UtcDateTime);
            using (Chrome.UseOverride(UiChrome.Kde, false)) {
                NativeMenu recent = MainWindow.BuildOpenRecentMenu(library.Service, null, null, _ => { }, () => { });
                Assert.Equal(["iron__gears", "Clear Recent Graphs"], recent.Items.OfType<NativeMenuItem>().Where(i => i is not NativeMenuItemSeparator).Select(i => i.Header));
            }
            using (Chrome.UseOverride(UiChrome.Mac, true)) {
                NativeMenu recent = MainWindow.BuildOpenRecentMenu(library.Service, null, null, _ => { }, () => { });
                Assert.Equal(["iron_gears", "Clear Menu"], recent.Items.OfType<NativeMenuItem>().Where(i => i is not NativeMenuItemSeparator).Select(i => i.Header));
            }
        }

        [Fact]
        public void NoMacOnlyCommandIsPresent() {
            HashSet<MenuCommand> present = [.. MenuText.Commands(KdeMenu())];
            Assert.DoesNotContain(present, c => c is MenuCommand.Hide or MenuCommand.HideOthers or MenuCommand.ShowAll or MenuCommand.Minimize
                or MenuCommand.Zoom or MenuCommand.BringAllToFront or MenuCommand.CustomizeToolbar);
        }
    }
}
