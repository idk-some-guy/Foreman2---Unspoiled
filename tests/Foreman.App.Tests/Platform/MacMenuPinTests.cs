using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Foreman.App.Services;
using Foreman.App.Tests.support;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public sealed class MacMenuPinTests : IDisposable {
        public void Dispose() => MacPins.CloseAll();

        private static string Golden() =>
            Normalise(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Platform", "MacMenu.golden.txt")));

        private static string Normalise(string text) =>
            string.Join("\n", text.ReplaceLineEndings("\n").Split('\n').Select(line => line.TrimEnd())).TrimEnd('\n') + "\n";

        [AvaloniaFact]
        public void MacMenuMatchesTheRecording() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            MainWindow window = MacPins.OpenMainWindow();
            string actual = MenuSnapshot.Write(NativeMenu.GetMenu(window)!) + MenuSnapshot.Write(MainWindow.BuildAppMenu());
            Assert.Equal(Golden(), Normalise(actual));
        }

        [AvaloniaFact]
        public void MacMenuHasTheRecordedItemCount() {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            MainWindow window = MacPins.OpenMainWindow();
            int live = MenuSnapshot.Items(NativeMenu.GetMenu(window)!).Count + MenuSnapshot.Items(MainWindow.BuildAppMenu()).Count;
            Assert.Equal(Golden().Split('\n', StringSplitOptions.RemoveEmptyEntries).Length, live);
        }

        [AvaloniaTheory]
        [InlineData("Sync Research…", "Meta+R", true)]
        [InlineData("Sync Research From Another Save…", "Shift+Meta+R", true)]
        [InlineData("Research", "Alt+Meta+R", true)]
        [InlineData("Show Logistics", "Alt+Meta+L", true)]
        [InlineData("Show Networks", "Alt+Meta+N", true)]
        public void MacMenuKeepsTheResearchAndNetworkChords(string header, string gesture, bool enabled) {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            MainWindow window = MacPins.OpenMainWindow();
            NativeMenuItem item = MenuSnapshot.Find(NativeMenu.GetMenu(window)!, header);
            Assert.Equal(gesture, MenuSnapshot.Gesture(item.Gesture));
            Assert.Equal(enabled, item.IsEnabled);
        }

        [AvaloniaTheory]
        [InlineData("Sync Research…")]
        [InlineData("Sync Research From Another Save…")]
        public void MacSyncItemsAreDisabledWithNoDocument(string header) {
            using var mac = PlatformModifiers.UseIsMacOs(true);
            MainWindow window = MacPins.OpenMainWindow();
            window.IsDocumentOpen = false;
            Assert.False(MenuSnapshot.Find(NativeMenu.GetMenu(window)!, header).IsEnabled);
        }
    }
}
