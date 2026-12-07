using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Services;
using Foreman.App.Tests.Inspector;
using Foreman.App.Tests.support;
using Foreman.App.Views;
using Foreman.App.Views.Sheets;
using Foreman.App.Tests.Platform;
using Foreman.DataCaching;
using Foreman.DataCaching.Storage;
using Foreman.Graph;
using Foreman.Kit.Composites;
using Foreman.Kit.Platform;
using Foreman.Kit.Platform.Linux;
using Foreman.Models;
using Foreman.App.Canvas.Elements;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.Models.Research;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using AvaloniaWindow = Avalonia.Controls.Window;

namespace Foreman.App.Tests.Sheets {
    public sealed class ButtonOrderPerChromeTests : IDisposable {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
        private const string SavePath = "/tmp/saves/Megabase.zip";

        private readonly List<IDisposable> scopes = [];

        public void Dispose() {
            foreach (IDisposable scope in Enumerable.Reverse(scopes))
                scope.Dispose();
            scopes.Clear();
            MacPins.CloseAll();
        }

        private sealed class ChromeScope : IDisposable {
            private readonly IDisposable chrome;
            private readonly IDisposable layout;
            private readonly ResourceInclude? tokens;

            public ChromeScope(UiChrome which, bool hostIsMac = false) {
                chrome = Chrome.UseOverride(which, hostIsMac);
                layout = ButtonLayout.UseCurrent(ButtonLayout.Fallback);
                tokens = which == UiChrome.Mac ? null : ((App)Application.Current!).MergeChromeTokens(which);
                WindowScaler.SetScale(1.0);
            }

            public void Dispose() {
                if (tokens is not null)
                    Application.Current!.Resources.MergedDictionaries.Remove(tokens);
                WindowScaler.SetScale(1.0);
                layout.Dispose();
                chrome.Dispose();
            }
        }

        private void Enter(UiChrome which, bool hostIsMac = false) => scopes.Add(new ChromeScope(which, hostIsMac));

        private sealed record Shown(AvaloniaWindow Window, ButtonRow Row, Func<Task> Dismiss);

        private static Shown Settled(AvaloniaWindow window, ButtonRow row, Func<Task> dismiss) {
            AnimationClock.Settle();
            Dispatcher.UIThread.RunJobs();
            return new Shown(window, row, dismiss);
        }

        private static string[] ButtonLabels(ButtonRow row) =>
            [.. row.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible)
                .Select(b => (Point: b.TranslatePoint(new Point(0, 0), TopLevel.GetTopLevel(row)!)!.Value, Label: (string)b.Content!))
                .OrderBy(b => Math.Round(b.Point.Y / 14)).ThenBy(b => b.Point.X).Select(b => b.Label)];

        private static string? FocusedLabel(ButtonRow row) =>
            TopLevel.GetTopLevel(row)!.FocusManager!.GetFocusedElement() is Button { Content: string label } ? label : null;

        private static SaveFileInfo Info() {
            var info = new SaveFileInfo { TicksPlayed = 8_881_200 };
            info.ResearchBonuses[Foreman.Models.Research.ResearchFields.ExportKey(Foreman.Models.Research.ResearchField.LabSpeed)] = 0.8;
            return info;
        }

        private static SaveFileReader.Result Ok() => new() { Outcome = SaveFileLoadOutcome.Ok, SaveFileInfo = Info() };

        private static SaveFileReader.Result Failed() => new() { Outcome = SaveFileLoadOutcome.Abort, Failure = FactorioRunFailure.Crashed, CrashPhase = FactorioCrashPhase.ReadingSave };

        private static ResearchSyncSheet SyncSheet(Func<string, CancellationToken, SaveFileReader.Result> load) => SyncSheet(load, out _);

        private static ResearchSyncSheet SyncSheet(Func<string, CancellationToken, SaveFileReader.Result> load, out MainWindow main) {
            main = MacPins.OpenMainWindow();
            return new ResearchSyncSheet(main.GraphCanvas.Viewer.Graph, main.DataCache!, SavePath) { LoadPipelineStub = load };
        }

        private static (AvaloniaWindow Window, SheetHost Host, Task<T?> Result) Present<T>(SheetContent<T> sheet) {
            var window = new AvaloniaWindow { Width = 900, Height = 700, Content = new Panel() };
            ChromeClasses.Apply(window);
            window.Show();
            SheetHost host = SheetHost.For(window);
            Task<T?> result = host.ShowAsync(sheet);
            Dispatcher.UIThread.RunJobs();
            if (sheet is IAlertContent)
                AnimationClock.Settle();
            else
                AnimationClock.UntilSheetOpen(sheet);
            MacPins.Track(window);
            return (window, host, result);
        }

        private static async Task<Shown> OpenAsync(string surface) {
            switch (surface) {
                case "DeleteGraph": {
                    WelcomeWindow window = MacPins.OpenWelcome("Green");
                    Task delete = window.DeleteRowAsync(window.ViewModel.Rows.Single());
                    Dispatcher.UIThread.RunJobs();
                    AlertSheet alert = SheetHost.For(window).GetVisualDescendants().OfType<AlertSheet>().Single();
                    return Settled(window, alert.Buttons!, async () => {
                        alert.NoButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        await delete;
                    });
                }
                case "MissingIcons": {
                    Assert.SkipUnless(OperatingSystem.IsMacOS(), "The fixture lays out a macOS Factorio install.");
                    PresetImportSheet sheet = MacPins.ValidatedUpdateSheet();
                    Task<bool>? answer = null;
                    sheet.ProcessPresetStub = (_, _, _, name, _, _, confirm, _) => {
                        answer = confirm(3, 400);
                        return answer.ContinueWith(_ => new PresetImporter.Result { Outcome = PresetImportOutcome.Ok, NewPresetName = name }, TaskScheduler.Default);
                    };
                    (AvaloniaWindow window, SheetHost host, _) = Present(sheet);
                    Task run = sheet.RunImportAsync();
                    DateTime end = DateTime.UtcNow + Timeout;
                    while (!host.GetVisualDescendants().OfType<AlertSheet>().Any() && DateTime.UtcNow < end) {
                        Dispatcher.UIThread.RunJobs();
                        await Task.Delay(5);
                    }
                    AlertSheet alert = host.GetVisualDescendants().OfType<AlertSheet>().Single();
                    return Settled(window, alert.Buttons!, async () => {
                        alert.NoButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Dispatcher.UIThread.RunJobs();
                        await run.WaitAsync(Timeout);
                    });
                }
                case "BrowserFailure": {
                    MainWindow window = MacPins.OpenMainWindow();
                    _ = Foreman.App.Services.ExternalLinks.OpenAsync(window, new FailingLauncher(), ExternalLinks.RepositoryUrl);
                    Dispatcher.UIThread.RunJobs();
                    AlertSheet alert = Assert.IsType<AlertSheet>(SheetHost.For(window).Content);
                    return Settled(window, alert.Buttons!, () => {
                        alert.NoButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        return Task.CompletedTask;
                    });
                }
                case "VersionsSheet": {
                    var version = new GraphVersionRow { Id = Guid.NewGuid(), CreatedAt = DateTime.UtcNow, Kind = GraphVersionKind.Saved, NodeCount = 3 };
                    var sheet = new VersionBrowserSheet("Green", [version], DateTime.Now);
                    (AvaloniaWindow window, _, _) = Present(sheet);
                    return Settled(window, sheet.Buttons!, () => Task.CompletedTask);
                }
                case "SyncRunning": {
                    var gate = new ManualResetEventSlim();
                    var entered = new ManualResetEventSlim();
                    ResearchSyncSheet sheet = SyncSheet((_, _) => {
                        entered.Set();
                        gate.Wait(Timeout, CancellationToken.None);
                        return Ok();
                    });
                    (AvaloniaWindow window, _, Task<ResearchSyncOutcome> result) = Present(sheet);
                    Assert.True(entered.Wait(Timeout));
                    return Settled(window, sheet.Buttons!, async () => {
                        sheet.Cancel();
                        gate.Set();
                        await sheet.LastRun.WaitAsync(Timeout);
                        await result.WaitAsync(Timeout);
                        gate.Dispose();
                        entered.Dispose();
                    });
                }
                case "SyncFailure": {
                    ResearchSyncSheet sheet = SyncSheet((_, _) => Failed());
                    (AvaloniaWindow window, _, _) = Present(sheet);
                    await sheet.LastRun.WaitAsync(Timeout);
                    return Settled(window, sheet.Buttons!, () => Task.CompletedTask);
                }
                case "SyncStoredSaveMissing": {
                    ResearchSyncSheet sheet = SyncSheet((_, _) => Ok());
                    sheet.StoredSaveMissing = true;
                    (AvaloniaWindow window, _, _) = Present(sheet);
                    await sheet.LastRun.WaitAsync(Timeout);
                    return Settled(window, sheet.Buttons!, () => Task.CompletedTask);
                }
                case "SyncSuccess": {
                    ResearchSyncSheet sheet = SyncSheet((_, _) => Ok());
                    (AvaloniaWindow window, _, _) = Present(sheet);
                    await sheet.LastRun.WaitAsync(Timeout);
                    return Settled(window, sheet.Buttons!, () => Task.CompletedTask);
                }
                case "FirstSyncNotice":
                case "FirstSyncNoticeSingle": {
                    var sheet = new FirstSyncNoticeSheet(surface == "FirstSyncNotice" ? ["Electronic circuit", "Copper cable", "Plastic bar"] : ["Electronic circuit"]);
                    (AvaloniaWindow window, _, _) = Present(sheet);
                    return Settled(window, sheet.Buttons!, () => Task.CompletedTask);
                }
                case "LoadCargo": {
                    NetworkRig rig = NetworkRig.CreateWithRocketLift();
                    MacPins.Track(rig.Fx.Window);
                    RocketSiloNodeElement silo = rig.Silo(new System.Drawing.Point(0, 0));
                    RocketSiloNode domain = rig.SiloDomain(silo);
                    ItemQualityPair part = domain.Outputs.Single();
                    NodeId consumer = rig.Viewer.Session.Editor.CreateConsumerNode(part, new System.Drawing.Point(-300, -300));
                    rig.Connect(silo.ViewModel.Id, consumer, part, 1);
                    rig.Layout();
                    ChromeClasses.Apply(rig.Fx.Window);
                    Task<bool> ask = rig.Control.ConfirmLoadCargo(domain);
                    Dispatcher.UIThread.RunJobs();
                    AlertSheet alert = Assert.IsType<AlertSheet>(SheetHost.For(rig.Fx.Window).Content);
                    return Settled(rig.Fx.Window, alert.Buttons!, async () => {
                        alert.NoButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        await ask;
                        rig.Dispose();
                    });
                }
                case "DeleteNetwork": {
                    NetworkInspectorRig rig = NetworkInspectorRig.Open();
                    rig.Vm.IsPinned = true;
                    rig.Pump();
                    Network network = rig.Train("Iron line");
                    NodeId node = rig.Node(network);
                    rig.Load(node, "iron-plate", 10);
                    rig.Unload(node, "iron-plate", 10);
                    rig.Pump();
                    rig.List.Select(network);
                    rig.List.List.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Delete });
                    Dispatcher.UIThread.RunJobs();
                    AlertSheet alert = SheetHost.For(rig.Window).GetVisualDescendants().OfType<AlertSheet>().Single();
                    return Settled(rig.Window, alert.Buttons!, () => {
                        alert.NoButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        rig.Dispose();
                        return Task.CompletedTask;
                    });
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(surface), surface, null);
            }
        }

        private sealed class FailingLauncher : Avalonia.Platform.Storage.ILauncher {
            public Task<bool> LaunchUriAsync(Uri uri) => Task.FromResult(false);
            public Task<bool> LaunchFileAsync(Avalonia.Platform.Storage.IStorageItem storageItem) => Task.FromResult(false);
        }

        [AvaloniaTheory]
        [InlineData("DeleteGraph", UiChrome.Kde, "_Delete,Cancel", "Cancel", null)]
        [InlineData("DeleteGraph", UiChrome.Gnome, "Cancel,_Delete", null, "Cancel")]
        [InlineData("MissingIcons", UiChrome.Kde, "_Continue,Cancel", "_Continue", null)]
        [InlineData("MissingIcons", UiChrome.Gnome, "Cancel,_Continue", "_Continue", null)]
        [InlineData("BrowserFailure", UiChrome.Kde, "_Copy Link,OK", "_Copy Link", null)]
        [InlineData("BrowserFailure", UiChrome.Gnome, "OK,_Copy Link", "_Copy Link", null)]
        [InlineData("VersionsSheet", UiChrome.Kde, "_Delete Version…,_Restore,Cancel", "_Restore", null)]
        [InlineData("VersionsSheet", UiChrome.Gnome, "_Delete Version…,Cancel,_Restore", "_Restore", null)]
        [InlineData("SyncRunning", UiChrome.Kde, "_Sync,Cancel", "_Sync", null)]
        [InlineData("SyncRunning", UiChrome.Gnome, "Cancel,_Sync", "_Sync", null)]
        [InlineData("SyncFailure", UiChrome.Kde, "Show L_og…,_Try Again,Cancel", "_Try Again", null)]
        [InlineData("SyncFailure", UiChrome.Gnome, "Show L_og…,Cancel,_Try Again", "_Try Again", null)]
        [InlineData("SyncStoredSaveMissing", UiChrome.Kde, "_Choose Save…,Cancel", "_Choose Save…", null)]
        [InlineData("SyncStoredSaveMissing", UiChrome.Gnome, "Cancel,_Choose Save…", "_Choose Save…", null)]
        [InlineData("SyncSuccess", UiChrome.Kde, "Show _Research,Done", "Done", null)]
        [InlineData("SyncSuccess", UiChrome.Gnome, "Show _Research,Done", "Done", null)]
        [InlineData("FirstSyncNotice", UiChrome.Kde, "C_lear Them,_Keep Them,Cancel", "C_lear Them", null)]
        [InlineData("FirstSyncNotice", UiChrome.Gnome, "_Keep Them,Cancel,C_lear Them", "C_lear Them", null)]
        [InlineData("FirstSyncNoticeSingle", UiChrome.Kde, "C_lear It,_Keep It,Cancel", "C_lear It", null)]
        [InlineData("FirstSyncNoticeSingle", UiChrome.Gnome, "_Keep It,Cancel,C_lear It", "C_lear It", null)]
        [InlineData("LoadCargo", UiChrome.Kde, "Load _Cargo,Cancel", "Load _Cargo", null)]
        [InlineData("LoadCargo", UiChrome.Gnome, "Cancel,Load _Cargo", "Load _Cargo", null)]
        [InlineData("DeleteNetwork", UiChrome.Kde, "_Delete,Cancel", "Cancel", null)]
        [InlineData("DeleteNetwork", UiChrome.Gnome, "Cancel,_Delete", null, "Cancel")]
        public async Task EverySurfaceOrdersItsButtonsPerChrome(string surface, UiChrome chrome, string labels, string? defaultButton, string? focused) {
            Enter(chrome);
            Shown shown = await OpenAsync(surface);

            Assert.Equal(labels, string.Join(",", ButtonLabels(shown.Row)));
            Assert.Equal(defaultButton, shown.Row.GetVisualDescendants().OfType<Button>().SingleOrDefault(b => b.IsDefault)?.Content);
            Assert.Equal(focused, FocusedLabel(shown.Row));
            char[] keys = [.. labels.Split(',').Where(l => l.Contains('_')).Select(l => char.ToUpperInvariant(l[l.IndexOf('_') + 1]))];
            Assert.Equal(keys.Length, keys.Distinct().Count());
            Assert.All(labels.Split(','), l => Assert.True(l is not ("Cancel" or "OK" or "Done" or "Close") || !l.Contains('_')));

            await shown.Dismiss();
        }

        [AvaloniaFact]
        public async Task AnAlertRaisedFromAnotherThreadKeepsTheChromeItWasRequestedUnder() {
            Assert.SkipUnless(OperatingSystem.IsMacOS(), "The fixture lays out a macOS Factorio install.");
            Enter(UiChrome.Kde);
            PresetImportSheet sheet = MacPins.ValidatedUpdateSheet();
            sheet.ProcessPresetStub = (_, _, _, name, _, _, confirm, _) => {
                Task<bool> answer = confirm(3, 400);
                return answer.ContinueWith(_ => new PresetImporter.Result { Outcome = PresetImportOutcome.Ok, NewPresetName = name }, TaskScheduler.Default);
            };
            (AvaloniaWindow window, SheetHost host, _) = Present(sheet);
            Task run = sheet.RunImportAsync();
            DateTime end = DateTime.UtcNow + Timeout;
            while (!host.GetVisualDescendants().OfType<AlertSheet>().Any() && DateTime.UtcNow < end) {
                using (Chrome.UseOverride(UiChrome.Gnome, false))
                    Dispatcher.UIThread.RunJobs();
                await Task.Delay(5);
            }
            AlertSheet alert = host.GetVisualDescendants().OfType<AlertSheet>().Single();
            Shown shown = Settled(window, alert.Buttons!, async () => {
                alert.NoButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                await run.WaitAsync(Timeout);
            });

            Assert.Equal("_Continue,Cancel", string.Join(",", ButtonLabels(shown.Row)));

            await shown.Dismiss();
        }

        [AvaloniaFact]
        public async Task MacLabelsCarryNoUnderscore() {
            Enter(UiChrome.Mac, hostIsMac: true);
            Shown shown = await OpenAsync("DeleteGraph");
            Assert.Equal("Delete,Cancel", string.Join(",", ButtonLabels(shown.Row)));
            await shown.Dismiss();
        }

        [AvaloniaFact]
        public async Task AltDConfirmsDeleteGraphUnderKdeAndControlBackspaceDoesNothing() {
            Enter(UiChrome.Kde);
            WelcomeWindow window = MacPins.OpenWelcome("Green");
            Task delete = window.DeleteRowAsync(window.ViewModel.Rows.Single());
            Dispatcher.UIThread.RunJobs();
            AlertSheet alert = SheetHost.For(window).GetVisualDescendants().OfType<AlertSheet>().Single();
            AnimationClock.Settle();
            alert.NoButtonControl.Focus();

            window.KeyPressQwerty(PhysicalKey.Backspace, RawInputModifiers.Control);
            window.KeyReleaseQwerty(PhysicalKey.Backspace, RawInputModifiers.Control);
            Dispatcher.UIThread.RunJobs();
            Assert.False(delete.IsCompleted);

            window.KeyPressQwerty(PhysicalKey.D, RawInputModifiers.Alt);
            window.KeyReleaseQwerty(PhysicalKey.D, RawInputModifiers.Alt);
            Dispatcher.UIThread.RunJobs();
            await delete.WaitAsync(Timeout);
            Assert.Empty(window.ViewModel.Rows);
        }

        [AvaloniaFact]
        public async Task AltDOnTheDeleteVersionConfirmDeletesTheVersionWithoutOpeningASecondConfirm() {
            Enter(UiChrome.Kde);
            var version = new GraphVersionRow { Id = Guid.NewGuid(), CreatedAt = DateTime.UtcNow, Kind = GraphVersionKind.Saved, NodeCount = 3 };
            var deleted = new List<Guid>();
            var window = new AvaloniaWindow { Width = 900, Height = 700, Content = new Panel() };
            ChromeClasses.Apply(window);
            window.Show();
            var sheet = new VersionBrowserSheet("Green", [version], DateTime.Now) {
                ConfirmDeleteAsync = () => Dialogs.ShowDestructiveConfirmAsync(window, "Delete this version?", "You can\u2019t undo this action.", "_Delete"),
                DeleteVersion = deleted.Add,
            };
            SheetHost host = SheetHost.For(window);
            Task<Guid?> result = host.ShowAsync(sheet);
            Dispatcher.UIThread.RunJobs();
            AnimationClock.UntilSheetOpen(sheet);
            MacPins.Track(window);
            sheet.VersionListControl.SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();

            sheet.DeleteButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            AlertSheet alert = host.GetVisualDescendants().OfType<AlertSheet>().Single();
            AnimationClock.Settle();
            alert.NoButtonControl.Focus();

            window.KeyPressQwerty(PhysicalKey.D, RawInputModifiers.Alt);
            window.KeyReleaseQwerty(PhysicalKey.D, RawInputModifiers.Alt);
            DateTime end = DateTime.UtcNow + Timeout;
            while (deleted.Count == 0 && DateTime.UtcNow < end) {
                Dispatcher.UIThread.RunJobs();
                await Task.Delay(5);
            }
            AnimationClock.Settle();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal([version.Id], deleted);
            Assert.Empty(host.GetVisualDescendants().OfType<AlertSheet>());
            Assert.False(result.IsCompleted);
            sheet.CancelButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Null(await result.WaitAsync(Timeout));
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public async Task ClosingAnAlertReturnsFocusToTheCoveredSheetAndEscapeStillCancelsIt(UiChrome chrome) {
            Enter(chrome);
            var version = new GraphVersionRow { Id = Guid.NewGuid(), CreatedAt = DateTime.UtcNow, Kind = GraphVersionKind.Saved, NodeCount = 3 };
            var sheet = new VersionBrowserSheet("Green", [version], DateTime.Now);
            (AvaloniaWindow window, SheetHost host, Task<Guid?> result) = Present(sheet);
            sheet.CancelButtonControl.Focus();
            Dispatcher.UIThread.RunJobs();

            Task<bool> ask = Dialogs.ShowConfirmAsync(window, "Discard?", "Sure?");
            Dispatcher.UIThread.RunJobs();
            AlertSheet alert = host.GetVisualDescendants().OfType<AlertSheet>().Single();
            AnimationClock.Settle();
            alert.NoButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(await ask.WaitAsync(Timeout));
            AnimationClock.Settle();
            Dispatcher.UIThread.RunJobs();

            Assert.Same(sheet.CancelButtonControl, window.FocusManager!.GetFocusedElement());
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.Null(await result.WaitAsync(Timeout));
        }

        [AvaloniaFact]
        public async Task CommandBackspaceStillConfirmsDeleteGraphOnTheMac() {
            Enter(UiChrome.Mac, hostIsMac: true);
            WelcomeWindow window = MacPins.OpenWelcome("Green");
            Task delete = window.DeleteRowAsync(window.ViewModel.Rows.Single());
            Dispatcher.UIThread.RunJobs();
            AlertSheet alert = SheetHost.For(window).GetVisualDescendants().OfType<AlertSheet>().Single();
            AnimationClock.Settle();
            alert.NoButtonControl.Focus();

            window.KeyPressQwerty(PhysicalKey.Backspace, RawInputModifiers.Meta);
            window.KeyReleaseQwerty(PhysicalKey.Backspace, RawInputModifiers.Meta);
            Dispatcher.UIThread.RunJobs();
            await delete.WaitAsync(Timeout);
            Assert.Empty(window.ViewModel.Rows);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, false, RawInputModifiers.Control)]
        [InlineData(UiChrome.Gnome, false, RawInputModifiers.Control)]
        [InlineData(UiChrome.Mac, true, RawInputModifiers.Meta)]
        public async Task ThePrimaryPeriodCancelsASheet(UiChrome chrome, bool hostIsMac, RawInputModifiers modifier) {
            Enter(chrome, hostIsMac);
            var sheet = new RenameGraphSheet("Green");
            (AvaloniaWindow window, _, Task<string?> result) = Present(sheet);

            window.KeyPressQwerty(PhysicalKey.Period, modifier);
            window.KeyReleaseQwerty(PhysicalKey.Period, modifier);
            Dispatcher.UIThread.RunJobs();

            Assert.Null(await result.WaitAsync(Timeout));
        }

        [AvaloniaFact]
        public async Task OnTheMacCommandPeriodCancelsAndControlPeriodDoesNot() {
            Enter(UiChrome.Mac, hostIsMac: true);
            var sheet = new RenameGraphSheet("Green");
            (AvaloniaWindow window, _, Task<string?> result) = Present(sheet);

            window.KeyPressQwerty(PhysicalKey.Period, RawInputModifiers.Control);
            window.KeyReleaseQwerty(PhysicalKey.Period, RawInputModifiers.Control);
            Dispatcher.UIThread.RunJobs();
            Assert.False(result.IsCompleted);

            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.Null(await result.WaitAsync(Timeout));
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public async Task SyncSheetSuccessEscapeIsDone(UiChrome chrome) {
            Enter(chrome);
            ResearchSyncSheet sheet = SyncSheet((_, _) => Ok());
            (AvaloniaWindow window, _, Task<ResearchSyncOutcome> result) = Present(sheet);
            await sheet.LastRun.WaitAsync(Timeout);
            sheet.DefaultButtonControl.Focus();

            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(ResearchSyncOutcome.Synced, await result.WaitAsync(Timeout));
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, PhysicalKey.Escape, RawInputModifiers.None)]
        [InlineData(UiChrome.Kde, PhysicalKey.Period, RawInputModifiers.Control)]
        [InlineData(UiChrome.Gnome, PhysicalKey.Escape, RawInputModifiers.None)]
        [InlineData(UiChrome.Gnome, PhysicalKey.Period, RawInputModifiers.Control)]
        public async Task SyncSheetRunningCancelsWithNothingReplaced(UiChrome chrome, PhysicalKey key, RawInputModifiers modifier) {
            Enter(chrome);
            using var gate = new ManualResetEventSlim();
            using var entered = new ManualResetEventSlim();
            ResearchSyncSheet sheet = SyncSheet((_, _) => {
                entered.Set();
                gate.Wait(Timeout, CancellationToken.None);
                return Ok();
            }, out MainWindow main);
            ResearchState before = main.GraphCanvas.Viewer.Graph.Research;
            (AvaloniaWindow window, _, Task<ResearchSyncOutcome> result) = Present(sheet);
            Assert.True(entered.Wait(Timeout));
            sheet.CancelButtonControl.Focus();

            window.KeyPressQwerty(key, modifier);
            window.KeyReleaseQwerty(key, modifier);
            Dispatcher.UIThread.RunJobs();
            gate.Set();

            Assert.Equal(ResearchSyncOutcome.Cancelled, await result.WaitAsync(Timeout));
            await sheet.LastRun.WaitAsync(Timeout);
            Assert.Same(before, main.GraphCanvas.Viewer.Graph.Research);
        }

        [AvaloniaFact]
        public async Task TheFirstSyncNoticeStacksOnTheSyncSheetWhichStaysDimmedUnderIt() {
            Enter(UiChrome.Kde);
            ResearchSyncSheet sheet = SyncSheet((_, _) => Ok(), out MainWindow main);
            ProductionGraph graph = main.GraphCanvas.Viewer.Graph;
            DataCache cache = main.DataCache!;
            graph.CreateRecipeNode(new RecipeQualityPair(cache.Recipes["iron-gear-wheel"], cache.DefaultQuality!), System.Drawing.Point.Empty).ExtraProductivityBonus = 0.1;
            (AvaloniaWindow window, SheetHost host, Task<ResearchSyncOutcome> result) = Present(sheet);

            DateTime end = DateTime.UtcNow + Timeout;
            while (!host.GetVisualDescendants().OfType<FirstSyncNoticeSheet>().Any() && DateTime.UtcNow < end) {
                Dispatcher.UIThread.RunJobs();
                await Task.Delay(5);
            }
            FirstSyncNoticeSheet notice = host.GetVisualDescendants().OfType<FirstSyncNoticeSheet>().Single();
            AnimationClock.Settle();

            SheetFrame syncFrame = SheetFixture.FrameOf(host, sheet);
            Assert.True(syncFrame.IsOpen);
            Assert.Equal(1, syncFrame.GetVisualDescendants().OfType<Scrim>().Single().Opacity);
            Assert.True(host.Children.IndexOf(notice) > host.Children.IndexOf(syncFrame));
            Assert.Same(sheet, host.Content);

            notice.CancelButtonControl.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(ResearchSyncOutcome.Cancelled, await result.WaitAsync(Timeout));
            Assert.NotNull(window);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, "Settings")]
        [InlineData(UiChrome.Gnome, "Preferences")]
        public async Task TheAlertCopyNamesTheSettingsWindowPerChrome(UiChrome chrome, string word) {
            Enter(chrome);
            var info = Info();
            info.Mods["base"] = "2.1.30";
            ResearchSyncSheet sheet = SyncSheet((_, _) => new SaveFileReader.Result { Outcome = SaveFileLoadOutcome.Ok, SaveFileInfo = info });
            Present(sheet);
            await sheet.LastRun.WaitAsync(Timeout);

            Assert.EndsWith($"import the preset again in {word} > Presets.", sheet.VersionNoteText);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde, "_Add,Close")]
        [InlineData(UiChrome.Gnome, "Close,_Add")]
        public void AddToGraphFooterOrder(UiChrome chrome, string expected) {
            Enter(chrome);
            var window = MacPins.Track(new AddBrowserWindow());
            window.Show();
            ButtonRow footer = window.GetVisualDescendants().OfType<ButtonRow>().Single();
            Assert.Equal(expected, string.Join(",", ButtonLabels(footer)));
        }
    }
}
