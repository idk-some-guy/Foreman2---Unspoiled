using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Tests.support;
using Foreman.Kit.Composites;
using Foreman.Kit.Platform;
using Foreman.Kit.Platform.Linux;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public sealed class PreviewFrameTests {
        [AvaloniaFact]
        public void KdePreviewOnAMacHostUsesFullDecorationsAndTheInWindowMenuBar() {
            using var rig = LinuxFrameRig.Open(UiChrome.Kde, hostIsMac: true);
            MainWindow window = rig.Window;
            window.ViewModel.DocumentName = "Megabase";
            window.ViewModel.IsDirty = true;
            Dispatcher.UIThread.RunJobs();

            Assert.True(Chrome.IsPreview);
            Assert.Equal(WindowDecorations.Full, window.WindowDecorations);
            Assert.False(window.ExtendClientAreaToDecorationsHint);
            Assert.True(window.MenuBarRowControl!.IsVisible);
            Assert.Null(NativeMenu.GetMenu(window));
            Assert.Equal("Megabase [modified] — Foreman 2", window.Title);
            Assert.Equal(KeyModifiers.Control, PlatformModifiers.Primary);
        }

        [AvaloniaFact]
        public void GnomePreviewOnAMacHostDrawsItsOwnHeaderBarAndButtons() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome, hostIsMac: true);
            MainWindow window = rig.Window;
            Dispatcher.UIThread.RunJobs();

            Assert.True(Chrome.IsPreview);
            Assert.Equal(WindowDecorations.None, window.WindowDecorations);
            Assert.True(window.ExtendClientAreaToDecorationsHint);
            Assert.NotNull(window.MainHeaderBar);
            WindowButtons trailing = window.GetVisualDescendants().OfType<WindowButtons>().Single(b => b.Name == "PART_Trailing");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => b.Name == "PART_Minimize");
            Button close = trailing.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_Close");
            Assert.True(close.IsVisible);
            Assert.Equal(KeyModifiers.Control, PlatformModifiers.Primary);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => b.Name == "PART_Maximize");
        }

        [AvaloniaFact]
        public void GnomePreviewMaximizeButtonTogglesTheWindowState() {
            using var rig = LinuxFrameRig.Open(UiChrome.Gnome, hostIsMac: true, buttons: ButtonLayout.Parse(":minimize,maximize,close"));
            MainWindow window = rig.Window;
            window.WindowState = WindowState.Normal;
            Dispatcher.UIThread.RunJobs();
            Button maximize = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PART_Maximize");

            maximize.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(WindowState.Maximized, window.WindowState);
        }
    }
}
