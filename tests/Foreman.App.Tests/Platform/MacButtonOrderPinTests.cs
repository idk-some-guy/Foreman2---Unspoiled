using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Services;
using Foreman.App.Tests.support;
using Foreman.App.Views;
using Foreman.App.Views.Sheets;
using Foreman.DataCaching;
using Foreman.DataCaching.Storage;
using Foreman.Kit.Composites;
using Foreman.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using AvaloniaWindow = Avalonia.Controls.Window;

namespace Foreman.App.Tests.Platform {
    [UnsupportedOSPlatform("windows")]
    public sealed class MacButtonOrderPinTests : IDisposable {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
        private const string SavePath = "/tmp/saves/Megabase.zip";

        public void Dispose() => MacPins.CloseAll();

        private static string Describe(AvaloniaWindow window, ButtonRow? row) {
            AnimationClock.Settle();
            Dispatcher.UIThread.RunJobs();
            Button[] buttons = [.. row!.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible)];
            var lines = new List<List<(Point Point, string Label)>>();
            foreach (var entry in buttons
                .Select(b => (Point: b.TranslatePoint(new Point(0, 0), window)!.Value, Label: (string)b.Content! + (b.IsEnabled ? "" : " (disabled)")))
                .OrderBy(b => b.Point.Y)) {
                if (lines.Count == 0 || entry.Point.Y - lines[^1][0].Point.Y > 14)
                    lines.Add([]);
                lines[^1].Add(entry);
            }
            string labels = string.Join(" · ", lines.Select(line => string.Join(" · ", line.OrderBy(b => b.Point.X).Select(b => b.Label))));
            object? focus = TopLevel.GetTopLevel(row)!.FocusManager!.GetFocusedElement();
            string focused = focus is Button button ? (string)button.Content! : focus?.GetType().Name ?? "none";
            return $"{labels} | default {row!.ResolveDefaultButton()?.Content} | focus {focused}";
        }

        private static SaveFileInfo Info() {
            var info = new SaveFileInfo { TicksPlayed = 8_881_200 };
            info.ResearchBonuses[Foreman.Models.Research.ResearchFields.ExportKey(Foreman.Models.Research.ResearchField.LabSpeed)] = 0.8;
            return info;
        }

        private static SaveFileReader.Result Ok() => new() { Outcome = SaveFileLoadOutcome.Ok, SaveFileInfo = Info() };

        private static SaveFileReader.Result Failed() => new() { Outcome = SaveFileLoadOutcome.Abort, Failure = FactorioRunFailure.Crashed, CrashPhase = FactorioCrashPhase.ReadingSave };

        private static ResearchSyncSheet SyncSheet(Func<string, CancellationToken, SaveFileReader.Result> load) {
            MainWindow main = MacPins.OpenMainWindow();
            return new ResearchSyncSheet(main.GraphCanvas.Viewer.Graph, main.DataCache!, SavePath) { LoadPipelineStub = load };
        }

        private static (AvaloniaWindow Window, SheetHost Host, Task<T?> Result) Present<T>(SheetContent<T> sheet) {
            (AvaloniaWindow window, SheetHost host, Task<T?> result) = SheetFixture.Present(sheet);
            MacPins.Track(window);
            return (window, host, result);
        }

        [AvaloniaFact]
        public async Task MacDeleteGraphAlert() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            WelcomeWindow window = MacPins.OpenWelcome("Green");
            Task delete = window.DeleteRowAsync(window.ViewModel.Rows.Single());
            Dispatcher.UIThread.RunJobs();
            AlertSheet alert = SheetHost.For(window).GetVisualDescendants().OfType<AlertSheet>().Single();
            Assert.Equal("Delete · Cancel | default Cancel | focus none", Describe(window, alert.Buttons));
            alert.NoButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await delete;
        }

        [AvaloniaFact]
        public async Task MacMissingIconsAlert() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            PresetImportSheet sheet = MacPins.ValidatedUpdateSheet();
            Task<bool>? answer = null;
            sheet.ProcessPresetStub = (_, _, _, name, _, _, confirm, _) => {
                answer = confirm(3, 400);
                return answer.ContinueWith(_ => new PresetImporter.Result { Outcome = PresetImportOutcome.Ok, NewPresetName = name }, TaskScheduler.Default);
            };
            (AvaloniaWindow window, SheetHost host, Task<bool?> result) = Present(sheet);
            Task run = sheet.RunImportAsync();
            DateTime end = DateTime.UtcNow + Timeout;
            while (!host.GetVisualDescendants().OfType<AlertSheet>().Any() && DateTime.UtcNow < end) {
                Dispatcher.UIThread.RunJobs();
                await Task.Delay(5);
            }
            AlertSheet alert = host.GetVisualDescendants().OfType<AlertSheet>().Single();
            Assert.Equal("Cancel · Continue | default Continue | focus none", Describe(window, alert.Buttons));
            alert.NoButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            await run.WaitAsync(Timeout);
            Assert.NotNull(result);
        }

        [AvaloniaFact]
        public async Task MacBrowserFailureAlert() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            MainWindow window = MacPins.OpenMainWindow();
            window.IsDocumentOpen = false;
            window.LauncherOverride = new FailingLauncher();
            MenuSnapshot.Find(Avalonia.Controls.NativeMenu.GetMenu(window)!, "Foreman 2 on GitHub").Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();
            AlertSheet alert = Assert.IsType<AlertSheet>(SheetHost.For(window).Content);
            Assert.Equal("OK · Copy Link | default Copy Link | focus none", Describe(window, alert.Buttons));
            alert.NoButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            await Task.CompletedTask;
        }

        [AvaloniaFact]
        public void MacVersionsSheet() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            var version = new GraphVersionRow { Id = Guid.NewGuid(), CreatedAt = DateTime.UtcNow, Kind = GraphVersionKind.Saved, NodeCount = 3 };
            var sheet = new VersionBrowserSheet("Green", [version], DateTime.Now);
            (AvaloniaWindow window, _, _) = Present(sheet);
            Assert.Equal("Delete Version… (disabled) · Cancel · Restore (disabled) | default Restore | focus ListBoxItem", Describe(window, sheet.Buttons));
        }

        [AvaloniaFact]
        public async Task MacSyncSheetRunning() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            using var gate = new ManualResetEventSlim();
            using var entered = new ManualResetEventSlim();
            ResearchSyncSheet sheet = SyncSheet((_, _) => {
                entered.Set();
                gate.Wait(Timeout, CancellationToken.None);
                return Ok();
            });
            (AvaloniaWindow window, _, Task<ResearchSyncOutcome> result) = Present(sheet);
            Assert.True(entered.Wait(Timeout));
            Assert.Equal("Cancel · Sync (disabled) | default Sync | focus none", Describe(window, sheet.Buttons));
            sheet.Cancel();
            gate.Set();
            await sheet.LastRun.WaitAsync(Timeout);
            Assert.Equal(ResearchSyncOutcome.Cancelled, await result.WaitAsync(Timeout));
        }

        [AvaloniaFact]
        public async Task MacSyncSheetFailure() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            ResearchSyncSheet sheet = SyncSheet((_, _) => Failed());
            (AvaloniaWindow window, _, _) = Present(sheet);
            await sheet.LastRun.WaitAsync(Timeout);
            Assert.Equal("Show Log… · Cancel · Try Again | default Try Again | focus none", Describe(window, sheet.Buttons));
        }

        [AvaloniaFact]
        public async Task MacSyncSheetStoredSaveMissing() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            ResearchSyncSheet sheet = SyncSheet((_, _) => Ok());
            sheet.StoredSaveMissing = true;
            (AvaloniaWindow window, _, _) = Present(sheet);
            await sheet.LastRun.WaitAsync(Timeout);
            Assert.Equal("Cancel · Choose Save… | default Choose Save… | focus none", Describe(window, sheet.Buttons));
        }

        [AvaloniaFact]
        public async Task MacSyncSheetSuccess() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            ResearchSyncSheet sheet = SyncSheet((_, _) => Ok());
            (AvaloniaWindow window, _, _) = Present(sheet);
            await sheet.LastRun.WaitAsync(Timeout);
            Assert.Equal("Show Research · Done | default Done | focus none", Describe(window, sheet.Buttons));
        }

        [AvaloniaFact]
        public void MacFirstSyncNotice() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            var sheet = new FirstSyncNoticeSheet(["Electronic circuit", "Copper cable", "Plastic bar"]);
            var window = MacPins.Track(new AvaloniaWindow { Width = 900, Height = 700, Content = new Panel() });
            window.Show();
            _ = SheetHost.For(window).ShowAsync(sheet);
            Assert.Equal("Keep Them · Cancel · Clear Them | default Clear Them | focus none", Describe(window, sheet.Buttons));
        }

        [AvaloniaFact]
        public async Task MacLoadCargoAlert() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            MainWindow window = MacPins.OpenMainWindow();
            Task<bool> ask = Dialogs.ShowConfirmAsync(window, "Load cargo into this silo?", "A silo with cargo uses its rocket parts itself, so the link from Rocket part to “Rocket silo” is deleted.", "Load Cargo");
            Dispatcher.UIThread.RunJobs();
            AlertSheet alert = SheetHost.For(window).GetVisualDescendants().OfType<AlertSheet>().Single();
            Assert.Equal("Cancel · Load Cargo | default Load Cargo | focus none", Describe(window, alert.Buttons));
            alert.NoButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(await ask);
        }

        [AvaloniaFact]
        public async Task MacDeleteNetworkAlert() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            MainWindow window = MacPins.OpenMainWindow();
            Task<bool> ask = Dialogs.ShowDestructiveConfirmAsync(window, "Delete “Iron line”?", "Its 1 node and their 2 links are deleted too.", "Delete");
            Dispatcher.UIThread.RunJobs();
            AlertSheet alert = SheetHost.For(window).GetVisualDescendants().OfType<AlertSheet>().Single();
            Assert.Equal("Delete · Cancel | default Cancel | focus none", Describe(window, alert.Buttons));
            alert.NoButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(await ask);
        }

        private sealed class FailingLauncher : Avalonia.Platform.Storage.ILauncher {
            public Task<bool> LaunchUriAsync(Uri uri) => Task.FromResult(false);
            public Task<bool> LaunchFileAsync(Avalonia.Platform.Storage.IStorageItem storageItem) => Task.FromResult(false);
        }
    }
}
