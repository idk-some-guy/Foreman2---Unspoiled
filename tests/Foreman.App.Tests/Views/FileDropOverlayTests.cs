using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.App.Services;
using Foreman.App.Tests.support;
using Foreman.App.Views;
using Foreman.DataCaching;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.App.Tests.Views {
    public sealed class FileDropOverlayTests : IDisposable {
        private static readonly Preset Vanilla = new("Factorio 2.0 Vanilla", false, false);

        private static IStorageFile FileAt(string path) =>
            (IStorageFile)Activator.CreateInstance(Type.GetType("Avalonia.Platform.Storage.FileIO.BclStorageFile, Avalonia.Base")!, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, [new FileInfo(path)], null)!;

        private readonly LibraryFixture library = new();
        private readonly List<IDisposable> scopes = [];
        private readonly Func<IReadOnlyList<string>, Task> previousOpener = ShellHost.DropOpener;
        private readonly List<string> opened = [];

        public FileDropOverlayTests() => ShellHost.DropOpener = paths => { opened.AddRange(paths); return Task.CompletedTask; };

        public void Dispose() {
            ShellHost.DropOpener = previousOpener;
            foreach (IDisposable scope in Enumerable.Reverse(scopes))
                scope.Dispose();
            library.Dispose();
            WelcomeWindow.ForgetSize();
            ShellHost.Context = null;
        }

        private void Linux(UiChrome chrome = UiChrome.Kde, bool hostIsMac = false) => scopes.Add(ChromeScope.Open(chrome, hostIsMac));

        private MainWindow OpenMain() {
            ShellFixture shell = ShellFixture.Open();
            scopes.Add(shell);
            return shell.Window;
        }

        private WelcomeWindow OpenWelcome() {
            var host = new WelcomeHost {
                Library = library.Service,
                Settings = new AppSettings { CurrentPresetName = Vanilla.Name },
                InstalledPresets = () => [Vanilla],
                NewGraph = () => Task.FromResult(true),
                OpenFile = () => Task.FromResult(false),
                OpenGraph = (_, _) => Task.FromResult(true),
            };
            var window = new WelcomeWindow(host);
            scopes.Add(new Closer(window));
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AnimationClock.Settle();
            return window;
        }

        private sealed class Closer(Window window) : IDisposable {
            public void Dispose() => window.Close();
        }

        private static FileDropOverlay? OverlayOf(Window window) => window.GetVisualDescendants().OfType<FileDropOverlay>().SingleOrDefault();

        private static DataTransfer Files(params string[] paths) {
            var data = new DataTransfer();
            foreach (string path in paths)
                data.Add(DataTransferItem.CreateFile(FileAt(path)));
            return data;
        }

        private static void Drag(Window window, RawDragEventType type, params string[] paths) {
            window.DragDrop(new Point(100, 100), type, Files(paths), DragDropEffects.Copy);
            Dispatcher.UIThread.RunJobs();
        }

        private static object Find(Window window, string key) {
            Assert.True(window.TryFindResource(key, window.ActualThemeVariant, out object? value));
            return value!;
        }

        private static Color Resource(Window window, string key) => (Color)Find(window, key);

        public static TheoryData<bool, UiChrome> Windows() => new() { { true, UiChrome.Kde }, { false, UiChrome.Kde }, { true, UiChrome.Gnome }, { false, UiChrome.Gnome } };

        private Window Open(bool main) => main ? OpenMain() : OpenWelcome();

        [AvaloniaTheory]
        [MemberData(nameof(Windows))]
        public void DragOverOneFjson_DrawsTheAccentFrameOverTheSoftFillAndTheOpenCapsule(bool main, UiChrome chrome) {
            Linux(chrome);
            Window window = Open(main);
            FileDropOverlay overlay = OverlayOf(window)!;
            Assert.False(overlay.IsVisible);

            Drag(window, RawDragEventType.DragEnter, "/tmp/a.fjson");
            window.UpdateLayout();

            Assert.True(overlay.IsVisible);
            Assert.Equal(new Thickness(2), overlay.Frame.BorderThickness);
            Assert.Equal(new Thickness(0), overlay.Frame.Margin);
            Assert.Equal(Resource(window, "Foreman.Color.Accent"), ((ISolidColorBrush)overlay.Frame.BorderBrush!).Color);
            Assert.Equal(Resource(window, "Foreman.Color.AccentSoft"), ((ISolidColorBrush)overlay.Frame.Background!).Color);
            Assert.Equal(new Rect(overlay.Bounds.Size), overlay.Frame.Bounds);
            Assert.Equal(16, overlay.Bounds.Height - overlay.Capsule.Bounds.Bottom);
            Assert.Equal(Avalonia.Layout.VerticalAlignment.Bottom, overlay.Capsule.VerticalAlignment);
            Assert.Equal("Open “a.fjson”", overlay.Capsule.GetVisualDescendants().OfType<TextBlock>().Single().Text);
            Avalonia.Controls.Shapes.Path glyph = overlay.Capsule.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single();
            Assert.Same(Find(window, "Kit.Glyph.Open.12"), glyph.Data);
            Assert.Equal(new Thickness((double)Find(window, "Foreman.Space.CapsuleLeading"), 0, (double)Find(window, "Foreman.Space.CapsuleTrailing"), 0), overlay.Capsule.Padding);
            Assert.False(overlay.IsHitTestVisible);
        }

        [AvaloniaFact]
        public void DragOverTwoFjson_ReadsOpenTwoGraphs_AndOtherFilesDoNotCount() {
            Linux();
            MainWindow window = OpenMain();

            Drag(window, RawDragEventType.DragEnter, "/tmp/a.fjson", "/tmp/b.FJSON", "/tmp/c.txt");

            Assert.Equal("Open 2 graphs", OverlayOf(window)!.Capsule.GetVisualDescendants().OfType<TextBlock>().Single().Text);
        }

        [AvaloniaTheory]
        [InlineData(true)]
        [InlineData(false)]
        public void DragWithoutAFjson_DrawsNothing(bool main) {
            Linux();
            Window window = Open(main);

            Drag(window, RawDragEventType.DragEnter, "/tmp/a.txt");
            Drag(window, RawDragEventType.DragOver, "/tmp/a.txt");

            Assert.False(OverlayOf(window)!.IsVisible);
        }

        [AvaloniaFact]
        public void TheOverlayHasNoTransition() {
            Linux();
            MainWindow window = OpenMain();
            FileDropOverlay overlay = OverlayOf(window)!;

            Drag(window, RawDragEventType.DragEnter, "/tmp/a.fjson");

            Assert.Null(overlay.Transitions);
            Assert.Null(overlay.Frame.Transitions);
            Assert.Null(overlay.Capsule.Transitions);
            Assert.Equal(1, overlay.Opacity);
        }

        [AvaloniaFact]
        public void LeavingTheWindow_HidesTheOverlay() {
            Linux();
            MainWindow window = OpenMain();
            Drag(window, RawDragEventType.DragEnter, "/tmp/a.fjson");

            Drag(window, RawDragEventType.DragLeave, "/tmp/a.fjson");

            Assert.False(OverlayOf(window)!.IsVisible);
        }

        [AvaloniaTheory]
        [InlineData(true)]
        [InlineData(false)]
        public void Dropping_SendsEachFjsonThroughOpenAndIgnoresTheRest(bool main) {
            Linux();
            Window window = Open(main);
            Drag(window, RawDragEventType.DragEnter, "/tmp/a.fjson", "/tmp/notes.txt", "/tmp/b.fjson");

            Drag(window, RawDragEventType.Drop, "/tmp/a.fjson", "/tmp/notes.txt", "/tmp/b.fjson");

            Assert.Equal(["/tmp/a.fjson", "/tmp/b.fjson"], opened);
            Assert.False(OverlayOf(window)!.IsVisible);
        }

        [AvaloniaFact]
        public void Dropping_NoFjson_OpensNothing() {
            Linux();
            MainWindow window = OpenMain();

            Drag(window, RawDragEventType.Drop, "/tmp/notes.txt");

            Assert.Empty(opened);
        }

        [AvaloniaTheory]
        [InlineData(true)]
        [InlineData(false)]
        public void OnAMacHost_NoOverlayAndNoDropTarget(bool main) {
            Linux(UiChrome.Kde, hostIsMac: true);
            Window window = Open(main);

            Drag(window, RawDragEventType.DragEnter, "/tmp/a.fjson");
            Drag(window, RawDragEventType.Drop, "/tmp/a.fjson");

            Assert.Null(OverlayOf(window));
            Assert.Empty(opened);
        }
    }
}
