using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Platform;
using Avalonia.Threading;
using Foreman.App.Services;
using Foreman.App.Tests.support;
using Foreman.App.Views;
using Foreman.App.Views.Research;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using Foreman.Kit.Platform;
using Foreman.Serialization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.App.Tests.Services {
    public sealed class ShellHostLinuxTests : IDisposable {
        private readonly IDisposable chrome;
        private readonly Action previousQuit = ShellHost.QuitApplication;
        private readonly List<string> quits = [];
        private readonly LibraryFixture library = new();

        public ShellHostLinuxTests() : this(false) { }

        private ShellHostLinuxTests(bool hostIsMac) {
            chrome = Chrome.UseOverride(UiChrome.Kde, hostIsMac);
            ShellHost.QuitApplication = () => quits.Add("quit");
        }

        public void Dispose() {
            ShellHost.QuitApplication = previousQuit;
            WelcomeLauncher.Current?.Close();
            WelcomeWindow.ForgetSize();
            library.Dispose();
            ShellHost.Context = null;
            ShellHost.ResetQueue();
            chrome.Dispose();
        }

        private MainWindow Open(bool welcomeAtLaunch) {
            ShellFixture shell = ShellFixture.Open();
            MainWindow window = library.Track(shell.Window);
            window.Settings = new AppSettings { CurrentPresetName = "Factorio 2.0 Vanilla", ShowWelcomeAtLaunch = welcomeAtLaunch };
            window.SettingsService = new SettingsService(library.NewTempDir());
            window.Library = library.Service;
            window.SaveVersion();
            ShellHost.Context = window.ShellContext;
            return window;
        }

        private static void AddSupplier(MainWindow window) {
            DataCache cache = window.DataCache!;
            window.GraphCanvas.Viewer.Graph.CreateSupplierNode(new ItemQualityPair(cache.Items["iron-plate"], cache.DefaultQuality!), System.Drawing.Point.Empty);
        }

        private static void Deactivate(MainWindow window) =>
            ((Action?)typeof(IWindowBaseImpl).GetProperty("Deactivated")!.GetValue(window.PlatformImpl))?.Invoke();

        private int StoredNodeCount() => library.Store.Get(library.Service.OpenGraphId!.Value)!.NodeCount;

        [AvaloniaFact]
        public void ClosingTheLastGraphWindow_WithWelcomeOff_Quits() {
            MainWindow window = Open(welcomeAtLaunch: false);

            window.Close();
            Dispatcher.UIThread.RunJobs();

            Assert.Single(quits);
            Assert.Null(WelcomeLauncher.Current);
        }

        [AvaloniaFact]
        public void ClosingTheLastGraphWindow_WithWelcomeOn_ShowsWelcomeAndKeepsRunning() {
            MainWindow window = Open(welcomeAtLaunch: true);

            window.Close();
            Dispatcher.UIThread.RunJobs();

            Assert.True(WelcomeLauncher.Current is { IsVisible: true });
            Assert.Empty(quits);
        }

        [AvaloniaFact]
        public void ClosingWelcome_WithNoGraphWindow_Quits() {
            MainWindow window = Open(welcomeAtLaunch: true);
            window.Close();
            Dispatcher.UIThread.RunJobs();

            WelcomeLauncher.Current!.Close();
            Dispatcher.UIThread.RunJobs();

            Assert.Single(quits);
        }

        [AvaloniaFact]
        public void ClosingWelcome_WhileAGraphWindowIsOpen_DoesNotQuit() {
            MainWindow window = Open(welcomeAtLaunch: true);
            WelcomeLauncher.Show(window.ShellContext!);

            WelcomeLauncher.Current!.Close();
            Dispatcher.UIThread.RunJobs();

            Assert.Empty(quits);
            Assert.True(window.IsVisible);
        }

        [AvaloniaFact]
        public void CtrlQ_FlushesTheAutosaveBeforeQuitting() {
            MainWindow window = Open(welcomeAtLaunch: false);
            AddSupplier(window);
            Assert.Equal(0, StoredNodeCount());
            var storedWhenQuitting = new List<int>();
            ShellHost.QuitApplication = () => storedWhenQuitting.Add(StoredNodeCount());

            WindowKeys.Press(window, Key.Q, KeyModifiers.Control);

            Assert.Equal([1], storedWhenQuitting);
        }

        [AvaloniaFact]
        public void ProcessExitAndTheSessionShutdownRequest_BothFlushTheAutosave() {
            MainWindow window = Open(welcomeAtLaunch: false);
            EventHandler<ShutdownRequestedEventArgs>? requested = null;
            Action? processExit = null;
            ShellHost.InstallQuitFlush(handler => requested = handler, action => processExit = action);
            AddSupplier(window);
            Assert.Equal(0, StoredNodeCount());

            requested!(null, null!);
            Assert.Equal(1, StoredNodeCount());
            AddSupplier(window);
            processExit!();

            Assert.Equal(2, StoredNodeCount());
        }

        private List<int> RecordSnapshotThreads() {
            var threads = new List<int>();
            Func<GraphSnapshot?>? original = library.Service.Snapshot;
            library.Service.Snapshot = () => {
                lock (threads)
                    threads.Add(Environment.CurrentManagedThreadId);
                return original!();
            };
            return threads;
        }

        private static void OnAnotherThread(Action action) {
            var thread = new Thread(() => action());
            thread.Start();
            thread.Join();
        }

        [AvaloniaFact]
        public void ProcessExitOffTheUiThread_TakesTheSnapshotOnTheUiThread() {
            MainWindow window = Open(welcomeAtLaunch: false);
            Action? processExit = null;
            ShellHost.InstallQuitFlush(_ => { }, action => processExit = action);
            AddSupplier(window);
            List<int> threads = RecordSnapshotThreads();

            Task exit = Task.Run(() => processExit!());
            while (!exit.IsCompleted) {
                Dispatcher.UIThread.RunJobs();
                Thread.Sleep(5);
            }
            exit.GetAwaiter().GetResult();

            Assert.Equal(1, StoredNodeCount());
            Assert.Equal([Environment.CurrentManagedThreadId], threads);
        }

        [AvaloniaFact]
        public void ProcessExitWithTheUiThreadBlocked_GivesUpAfterTheFlushBound_WithoutASnapshot() {
            MainWindow window = Open(welcomeAtLaunch: false);
            Action? processExit = null;
            ShellHost.InstallQuitFlush(_ => { }, action => processExit = action);
            AddSupplier(window);
            List<int> threads = RecordSnapshotThreads();

            var watch = System.Diagnostics.Stopwatch.StartNew();
            OnAnotherThread(processExit!);
            watch.Stop();

            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(6), watch.Elapsed.ToString());
            Assert.Empty(threads);
            Assert.Equal(0, StoredNodeCount());
        }

        [AvaloniaFact]
        public void ProcessExitWithNothingPending_DoesNotWaitForTheUiThread() {
            MainWindow window = Open(welcomeAtLaunch: false);
            Action? processExit = null;
            ShellHost.InstallQuitFlush(_ => { }, action => processExit = action);
            window.Library!.FlushAndWait();

            var watch = System.Diagnostics.Stopwatch.StartNew();
            OnAnotherThread(processExit!);
            watch.Stop();

            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), watch.Elapsed.ToString());
        }

        [AvaloniaFact]
        public void Deactivating_TheGraphWindow_FlushesTheAutosave() {
            MainWindow window = Open(welcomeAtLaunch: false);
            AddSupplier(window);
            Assert.Equal(0, StoredNodeCount());

            Deactivate(window);

            Assert.Equal(1, StoredNodeCount());
        }

        [AvaloniaFact]
        public void ClosingTheGraphWindow_ClosesItsResearchWindow() {
            MainWindow window = Open(welcomeAtLaunch: false);
            window.ShowResearch();
            Dispatcher.UIThread.RunJobs();
            ResearchWindow research = window.CurrentResearchWindow!;
            Assert.True(research.IsVisible);

            window.Close();
            Dispatcher.UIThread.RunJobs();

            Assert.False(research.IsVisible);
        }

        [AvaloniaFact]
        public async Task HandOff_OpensEachFjsonFileAndRaisesTheGraphWindow() {
            MainWindow window = Open(welcomeAtLaunch: false);
            window.PresetResolver = new PresetResolver(userPresetsDirectoryOverride: library.NewTempDir());
            window.GraphCanvas.Viewport.SetSize(800, 800);
            window.ApplyLoadedSettings();
            await window.NewGraphAsync();
            ShellHost.Context = window.ShellContext;
            string json = await EmptyVanillaGraphJsonAsync(window.DataCache!);
            string dir = library.NewTempDir();
            string first = Path.Combine(dir, "first.fjson");
            string second = Path.Combine(dir, "second.fjson");
            string other = Path.Combine(dir, "notes.txt");
            File.WriteAllText(first, json);
            File.WriteAllText(second, json);
            File.WriteAllText(other, "text");

            await ShellHost.HandOffAsync([first, other, second]).WaitAsync(TimeSpan.FromSeconds(30));

            Assert.Equal(["first", "second"], library.Service.All().Where(r => r.SourcePath is not null).Select(r => r.Name).Order());
            Assert.Equal(second, library.Service.Find(library.Service.OpenGraphId!.Value)!.SourcePath);
            Assert.True(window.IsVisible);
        }

        [AvaloniaFact]
        public async Task HandOff_WithNoFiles_ShowsTheWelcomeWindowWhenNoGraphWindowIsOpen() {
            MainWindow window = Open(welcomeAtLaunch: true);
            window.Close();
            Dispatcher.UIThread.RunJobs();
            WelcomeLauncher.Current!.Close();
            Dispatcher.UIThread.RunJobs();
            quits.Clear();

            await ShellHost.HandOffAsync([]);

            Assert.True(WelcomeLauncher.Current is { IsVisible: true });
        }

        private static Task<string> EmptyVanillaGraphJsonAsync(DataCache cache) => Task.FromResult(GraphSaveCodec.WriteViewerDocumentToString(new GraphViewerSaveDocument {
            Version = GraphSaveFormat.SaveFormatVersion,
            SavedPresetName = cache.PresetName,
            IncludedMods = new Dictionary<string, string>(cache.IncludedMods),
            ProductionGraph = GraphSaveCodec.BuildProductionGraph(new Foreman.ProductionGraph()),
        }));
    }

    public sealed class ShellHostMacHostTests : IDisposable {
        private static void Deactivate(MainWindow window) =>
            ((Action?)typeof(IWindowBaseImpl).GetProperty("Deactivated")!.GetValue(window.PlatformImpl))?.Invoke();

        private readonly IDisposable chrome = Chrome.UseOverride(UiChrome.Kde, hostIsMac: true);
        private readonly Action previousQuit = ShellHost.QuitApplication;
        private readonly LibraryFixture library = new();
        private int quits;

        public ShellHostMacHostTests() => ShellHost.QuitApplication = () => quits++;

        public void Dispose() {
            ShellHost.QuitApplication = previousQuit;
            WelcomeLauncher.Current?.Close();
            library.Dispose();
            ShellHost.Context = null;
            chrome.Dispose();
        }

        [AvaloniaFact]
        public void ClosingTheLastWindow_OnAMacHost_NeverQuits() {
            MainWindow window = library.Track(ShellFixture.Open().Window);
            window.Settings = new AppSettings { ShowWelcomeAtLaunch = false };
            window.SettingsService = new SettingsService(library.NewTempDir());
            window.Library = library.Service;
            ShellHost.Context = window.ShellContext;

            window.Close();
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(0, quits);
        }

        [AvaloniaFact]
        public void ClosingWelcome_OnAMacHost_NeverQuits() {
            MainWindow window = library.Track(ShellFixture.Open().Window);
            window.Settings = new AppSettings { ShowWelcomeAtLaunch = true };
            window.SettingsService = new SettingsService(library.NewTempDir());
            window.Library = library.Service;
            window.Close();
            Dispatcher.UIThread.RunJobs();

            WelcomeLauncher.Current!.Close();
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(0, quits);
        }

        [AvaloniaFact]
        public void TheGraphWindow_OnAMacHost_FlushesOnlyThroughTheLifetime() {
            MainWindow window = library.Track(ShellFixture.Open().Window);
            window.Settings = new AppSettings { ShowWelcomeAtLaunch = false };
            window.Library = library.Service;
            window.SaveVersion();
            DataCache cache = window.DataCache!;
            window.GraphCanvas.Viewer.Graph.CreateSupplierNode(new ItemQualityPair(cache.Items["iron-plate"], cache.DefaultQuality!), System.Drawing.Point.Empty);

            Deactivate(window);

            Assert.Equal(0, library.Store.Get(library.Service.OpenGraphId!.Value)!.NodeCount);
        }
    }
}
