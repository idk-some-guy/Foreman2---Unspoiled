using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.DataCaching;
using Foreman.Mac.Services;
using Foreman.Mac.UiTests.support;
using Foreman.Mac.Views.Sheets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.Mac.UiTests.Sheets {
    public class OutdatedPresetAlertTests {
        private static readonly Preset Old = new("Old Modpack", false, false);
        private static readonly Preset Bundled = new("Factorio 2.0 Vanilla", false, false);

        private static DataCache Outdated() => CacheVersions.Create(0, new FactorioGameVersion(2, 0, 28));

        private static (Window Owner, SheetHost Host) NewOwner() {
            var owner = new Window();
            owner.Show();
            return (owner, SheetHost.For(owner));
        }

        private static AlertSheet Shown(SheetHost host) => Assert.Single(host.GetVisualDescendants().OfType<AlertSheet>());

        private static void Click(Button button) {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }

        private static string Text(AlertSheet alert, string part) =>
            alert.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == part).Text ?? "";

        [AvaloniaFact]
        public void UserPreset_ShowsTheHeadlineBodyAndTheTwoButtons() {
            (Window owner, SheetHost host) = NewOwner();

            OutdatedPresetAlert.Present(owner, Old, Outdated(), (_, _, _) => Task.CompletedTask, (_, _) => Task.CompletedTask);
            Dispatcher.UIThread.RunJobs();

            AlertSheet alert = Shown(host);
            Assert.Equal("“Old Modpack” was made by an older version of Foreman.", Text(alert, "PART_Headline"));
            Assert.Equal("To get the latest fixes, update it from Factorio.", Text(alert, "PART_Informative"));
            Button[] buttons = [.. alert.Buttons!.Items.OfType<Button>()];
            Assert.Equal(["Not Now", "Update…"], buttons.Select(b => (string)b.Content!));
            Assert.Same(buttons[1], alert.DefaultButton);
            owner.Close();
        }

        [AvaloniaFact]
        public async Task Update_DismissesTheAlertFirst_ThenOpensTheUpdateOnTheSameWindow() {
            (Window owner, SheetHost host) = NewOwner();
            var calls = new List<(Window Owner, string Preset, bool AlertDismissed)>();
            AlertSheet? alert = null;

            Task presented = OutdatedPresetAlert.Present(owner, Old, Outdated(), (_, _, _) => Task.CompletedTask, (w, p) => {
                calls.Add((w, p.Name, alert!.Result.IsCompleted));
                return Task.CompletedTask;
            })!;
            Dispatcher.UIThread.RunJobs();
            alert = Shown(host);
            Click(alert.YesButtonControl);
            await presented.WaitAsync(TimeSpan.FromSeconds(10));

            (Window callOwner, string preset, bool alertDismissed) = Assert.Single(calls);
            Assert.Same(owner, callOwner);
            Assert.Equal("Old Modpack", preset);
            Assert.True(alertDismissed);
            owner.Close();
        }

        [AvaloniaFact]
        public async Task NotNow_DoesNotUpdate() {
            (Window owner, SheetHost host) = NewOwner();
            int updates = 0;

            Task presented = OutdatedPresetAlert.Present(owner, Old, Outdated(), (_, _, _) => Task.CompletedTask, (_, _) => { updates++; return Task.CompletedTask; })!;
            Dispatcher.UIThread.RunJobs();
            Click(Shown(host).NoButtonControl);
            await presented.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Equal(0, updates);
            owner.Close();
        }

        [AvaloniaFact]
        public async Task Escape_IsNotNow() {
            (Window owner, SheetHost host) = NewOwner();
            int updates = 0;

            Task presented = OutdatedPresetAlert.Present(owner, Old, Outdated(), (_, _, _) => Task.CompletedTask, (_, _) => { updates++; return Task.CompletedTask; })!;
            Dispatcher.UIThread.RunJobs();
            CanvasKeys.KeyDownOn(Shown(host).NoButtonControl, Avalonia.Input.Key.Escape);
            await presented.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Equal(0, updates);
            owner.Close();
        }

        [AvaloniaFact]
        public async Task BundledPreset_ShowsAnOkAlertWithoutUpdate() {
            (Window owner, SheetHost host) = NewOwner();
            var shown = new List<(string Title, string Message)>();
            int updates = 0;

            Task presented = OutdatedPresetAlert.Present(owner, Bundled, Outdated(), (_, title, message) => { shown.Add((title, message)); return Task.CompletedTask; }, (_, _) => { updates++; return Task.CompletedTask; })!;
            await presented.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Equal([("“Factorio 2.0 Vanilla” was made by an older version of Foreman.", "Built-in presets update with Foreman.")], shown);
            Assert.Empty(host.GetVisualDescendants().OfType<AlertSheet>());
            Assert.Equal(0, updates);
            owner.Close();
        }

        [AvaloniaFact]
        public void BundledPreset_RealAlert_HasOnlyOk() {
            (Window owner, SheetHost host) = NewOwner();

            OutdatedPresetAlert.Present(owner, Bundled, Outdated(), Dialogs.ShowWarningAsync, (_, _) => Task.CompletedTask);
            Dispatcher.UIThread.RunJobs();

            AlertSheet alert = Shown(host);
            Assert.Equal("Built-in presets update with Foreman.", Text(alert, "PART_Informative"));
            Assert.Equal(["OK"], alert.Buttons!.Items.OfType<Button>().Select(b => (string)b.Content!));
            owner.Close();
        }

        [AvaloniaFact]
        public void CurrentPreset_ShowsNoAlert() {
            (Window owner, SheetHost host) = NewOwner();

            Task? presented = OutdatedPresetAlert.Present(owner, Old, CacheVersions.Create(PresetExportFormat.CurrentVersion, new FactorioGameVersion(2, 0, 28)), (_, _, _) => Task.CompletedTask, (_, _) => Task.CompletedTask);

            Assert.Null(presented);
            Assert.Empty(host.GetVisualDescendants().OfType<AlertSheet>());
            owner.Close();
        }
    }
}
