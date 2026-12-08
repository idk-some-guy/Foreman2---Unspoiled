using Avalonia.Controls;
using Foreman.App.Platform.Linux;
using Foreman.Kit.Platform;
using System;
using System.Windows.Input;

namespace Foreman.App.Menus {
    public sealed record MenuSet(NativeMenu? MenuBar, NativeMenu? MainMenu, NativeMenu? GraphMenu, NativeMenu? LoadMenu);

    public static class MenuModel {
        public static MenuSet Build(UiChrome chrome, MainWindow window) => chrome switch {
            UiChrome.Mac => new MenuSet(window.BuildNativeMenu(), null, null, null),
            UiChrome.Kde => window.BuildKdeMenus(),
            _ => window.BuildGnomeMenus(),
        };

        public static NativeMenu BuildAppMenu() =>
            Chrome.HostIsMac ? MainWindow.BuildMacAppMenu() : throw new InvalidOperationException("The application menu exists on a Mac host only.");

        public static NativeMenu BuildWelcomeMenu(UiChrome chrome, Func<MenuCommand, ICommand?> resolve) => chrome switch {
            UiChrome.Kde => KdeMenuModel.BuildWelcomeMenu(resolve),
            UiChrome.Gnome => GnomeMenuModel.BuildWelcomeMenu(resolve),
            _ => throw new ArgumentOutOfRangeException(nameof(chrome), chrome, "The Mac Welcome window has no Main Menu."),
        };

        public static string SyncResearchHeader(UiChrome chrome, bool hasStoredSave) => chrome switch {
            UiChrome.Kde => hasStoredSave ? "S_ync Research" : "S_ync Research…",
            _ => hasStoredSave ? "Sync Research" : "Sync Research…",
        };
    }
}
