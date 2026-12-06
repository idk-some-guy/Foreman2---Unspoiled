using Avalonia.Controls;
using Avalonia.Threading;
using Foreman.App.Services;
using Foreman.App.Tests.Inspector;
using Foreman.App.Tests.support;
using Foreman.App.Views;
using Foreman.App.Views.Sheets;
using Foreman.DataCaching;
using Foreman.DataCaching.Storage;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Versioning;
using System.Threading.Tasks;

namespace Foreman.App.Tests.Platform {
    internal static class MacPins {
        private static readonly Preset Vanilla = new("Factorio 2.0 Vanilla", false, false);

        private static readonly List<IDisposable> Opened = [];

        public static void CloseAll() {
            foreach (IDisposable item in Opened)
                item.Dispose();
            Opened.Clear();
            WelcomeLauncher.Current?.Close();
            WelcomeWindow.ForgetSize();
            ShellHost.Context = null;
            ShellHost.ResetQueue();
        }

        public static MainWindow OpenMainWindow() {
            ShellFixture shell = ShellFixture.Open();
            Opened.Add(shell);
            return shell.Window;
        }

        public static WelcomeWindow OpenWelcome(string? graphName = null) {
            var library = new LibraryFixture();
            Opened.Add(library);
            if (graphName is not null)
                library.Store.Create(graphName, Vanilla.Name, "{}", 3, null, library.Clock.GetUtcNow().UtcDateTime);
            var host = new WelcomeHost {
                Library = library.Service,
                Settings = new AppSettings { CurrentPresetName = Vanilla.Name },
                SaveSettings = () => { },
                InstalledPresets = () => [Vanilla],
                LoadPreset = (_, _, _) => Task.FromResult(true),
                NewGraph = () => Task.FromResult(true),
                OpenFile = () => Task.FromResult(false),
                OpenGraph = (_, _) => Task.FromResult(true),
                ExportGraph = _ => Task.CompletedTask,
                RatePresets = _ => Task.FromResult(new List<PresetErrorPackage>()),
                HasOpenGraph = () => false,
            };
            var window = new WelcomeWindow(host);
            Opened.Add(new WindowCloser(window));
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AnimationClock.Settle();
            return window;
        }

        public static T Track<T>(T window) where T : Window {
            Opened.Add(new WindowCloser(window));
            return window;
        }

        [UnsupportedOSPlatform("windows")]
        public static PresetImportSheet ValidatedUpdateSheet() {
            PresetImportSheet sheet = AnySheet();
            string install = TempDirectory();
            string macOsDir = Path.Combine(install, "factorio.app", "Contents", "MacOS");
            Directory.CreateDirectory(macOsDir);
            string exePath = Path.Combine(macOsDir, "factorio");
            File.WriteAllText(exePath, "#!/bin/sh\nprintf 'Version: 2.0.28 (build 1, mac64, headless)\\n'\nexit 0\n");
            File.SetUnixFileMode(exePath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            sheet.FactorioLocationTextBoxControl.Text = Path.GetDirectoryName(macOsDir);
            string mods = TempDirectory();
            File.WriteAllText(Path.Combine(mods, "mod-list.json"), "{\"mods\":[]}");
            sheet.ModsLocationTextBoxControl.Text = mods;
            return sheet;
        }

        private static string TempDirectory() {
            string dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(dir);
            Opened.Add(new DirectoryDeleter(dir));
            return dir;
        }

        public static PresetImportSheet AnySheet() => PresetImportSheet.ForUpdate(new Preset("Old Modpack", false, false), []);

        public static Window Create(Type type) {
            if (type == typeof(MainWindow))
                return OpenMainWindow();
            if (type == typeof(WelcomeWindow))
                return OpenWelcome();
            if (type == typeof(GalleryWindow)) {
                DataCache cache = Task.Run(InspectorTestSupport.GetCacheAsync).GetAwaiter().GetResult();
                return Track(new GalleryWindow(cache, new AppSettings()));
            }
            return Track((Window)Activator.CreateInstance(type)!);
        }

        private sealed class DirectoryDeleter(string path) : IDisposable {
            public void Dispose() => Directory.Delete(path, true);
        }

        private sealed class WindowCloser(Window window) : IDisposable {
            public void Dispose() => window.Close();
        }
    }
}
