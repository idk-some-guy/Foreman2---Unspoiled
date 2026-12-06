using Avalonia.Platform.Storage;
using Foreman.App.Services;
using Foreman.App.Views.Sheets;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.App.Tests.Services {
    public sealed class FilePickerPinTests : IDisposable {
        private readonly List<string> directories = [];
        private readonly List<Uri> requested = [];

        public void Dispose() {
            foreach (string directory in directories.Where(Directory.Exists))
                Directory.Delete(directory, recursive: true);
        }

        private Task<IStorageFolder?> Folder(Uri uri) {
            requested.Add(uri);
            return Task.FromResult<IStorageFolder?>(null);
        }

        private string NewTempDir() {
            string dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(dir);
            directories.Add(dir);
            return dir;
        }

        public static TheoryData<UiChrome, bool> Hosts() => new() { { UiChrome.Kde, false }, { UiChrome.Gnome, false }, { UiChrome.Mac, true }, { UiChrome.Kde, true } };

        private static string Patterns(FilePickerFileType type) => $"{type.Name}|{string.Join(",", type.Patterns!)}";

        [Theory]
        [MemberData(nameof(Hosts))]
        public async Task OpenAndImport_KeepTheMacOptionsAndStartInTheSavedGraphsFolder(UiChrome chrome, bool hostIsMac) {
            using IDisposable scope = Chrome.UseOverride(chrome, hostIsMac);

            FilePickerOpenOptions open = await FilePickerOptions.OpenGraphAsync(Folder);
            FilePickerOpenOptions import = await FilePickerOptions.ImportGraphAsync(Folder);

            Assert.Equal(("Open Graph", false), (open.Title, open.AllowMultiple));
            Assert.Equal(("Import Graph", false), (import.Title, import.AllowMultiple));
            Assert.Equal(["Foreman files|*.fjson"], open.FileTypeFilter!.Select(Patterns));
            Assert.Equal(["Foreman files|*.fjson"], import.FileTypeFilter!.Select(Patterns));
            Assert.Equal([new Uri(Foreman.AppPaths.SavedGraphsDirectory), new Uri(Foreman.AppPaths.SavedGraphsDirectory)], requested);
        }

        [Theory]
        [MemberData(nameof(Hosts))]
        public async Task ExportGraph_KeepsTheMacOptions(UiChrome chrome, bool hostIsMac) {
            using IDisposable scope = Chrome.UseOverride(chrome, hostIsMac);

            FilePickerSaveOptions export = await FilePickerOptions.ExportGraphAsync(Folder, "My Graph.fjson");

            Assert.Equal(("Export Graph", "My Graph.fjson", ".fjson", true), (export.Title, export.SuggestedFileName, export.DefaultExtension, export.ShowOverwritePrompt));
            Assert.Equal(["Foreman files|*.fjson", "All files|*.*"], export.FileTypeChoices!.Select(Patterns));
            Assert.Equal([new Uri(Foreman.AppPaths.SavedGraphsDirectory)], requested);
        }

        [Theory]
        [MemberData(nameof(Hosts))]
        public async Task ExportImage_KeepsTheMacOptions(UiChrome chrome, bool hostIsMac) {
            using IDisposable scope = Chrome.UseOverride(chrome, hostIsMac);

            FilePickerSaveOptions image = await FilePickerOptions.ExportImageAsync(Folder);

            Assert.Equal(("Export an image", "Foreman Production Flowchart.png", "png", true), (image.Title, image.SuggestedFileName, image.DefaultExtension, image.ShowOverwritePrompt));
            Assert.Equal(["PNG files|*.png"], image.FileTypeChoices!.Select(Patterns));
            Assert.Equal([new Uri(Foreman.AppPaths.ExportedGraphsDirectory)], requested);
            Assert.Equal("Export an image", ImageExportSheet.SavePanelTitle);
        }

        [Theory]
        [MemberData(nameof(Hosts))]
        public async Task ChooseFactorioSave_KeepsTheMacOptions(UiChrome chrome, bool hostIsMac) {
            using IDisposable scope = Chrome.UseOverride(chrome, hostIsMac);
            string folder = NewTempDir();

            FilePickerOpenOptions pick = await FilePickerOptions.ChooseFactorioSaveAsync(Folder, folder);

            Assert.Equal(("Choose a Factorio Save", false), (pick.Title, pick.AllowMultiple));
            Assert.Equal(["factorio saves|*.zip"], pick.FileTypeFilter!.Select(Patterns));
            Assert.Equal([new Uri(folder)], requested);
        }

        [Fact]
        public async Task ChooseFactorioSave_WithNoFolder_StartsNowhere() {
            FilePickerOpenOptions pick = await FilePickerOptions.ChooseFactorioSaveAsync(Folder, "");

            Assert.Null(pick.SuggestedStartLocation);
            Assert.Empty(requested);
        }

        [Theory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void OnALinuxHost_TheSavePickerStartsInTheFactorioUserDataSaves(UiChrome chrome) {
            using IDisposable scope = Chrome.UseOverride(chrome, hostIsMac: false);
            string home = NewTempDir();
            string install = Path.Combine(home, ".factorio");
            Directory.CreateDirectory(Path.Combine(install, "bin", "x64"));
            File.WriteAllText(Path.Combine(install, "bin", "x64", "factorio"), "");
            Directory.CreateDirectory(Path.Combine(install, "config"));
            File.WriteAllText(Path.Combine(install, "config", "config.ini"), "[path]\nwrite-data=__PATH__system-write-data__\n");

            Assert.Equal(Path.Combine(home, ".factorio", "saves"), FilePickerOptions.FactorioSavesFolder(null, home));
        }

        [Fact]
        public void OnALinuxHost_AStoredSaveWinsOverTheDerivedFolder() {
            using IDisposable scope = Chrome.UseOverride(UiChrome.Kde, hostIsMac: false);
            string home = NewTempDir();
            string userData = Path.Combine(NewTempDir(), "factorio");
            string saves = Path.Combine(userData, "saves");
            Directory.CreateDirectory(saves);
            File.WriteAllText(Path.Combine(userData, "factorio-current.log"), "log");

            Assert.Equal(saves, FilePickerOptions.FactorioSavesFolder(saves, home));
        }

        [Fact]
        public void OnAMacHost_TheSavePickerStartsInApplicationSupport() {
            using IDisposable scope = Chrome.UseOverride(UiChrome.Mac, hostIsMac: true);
            string home = NewTempDir();
            string contents = Path.Combine(home, "Applications", "factorio.app", "Contents");
            Directory.CreateDirectory(Path.Combine(contents, "MacOS"));
            File.WriteAllText(Path.Combine(contents, "MacOS", "factorio"), "");
            string config = Path.Combine(home, "Library", "Application Support", "factorio", "config");
            Directory.CreateDirectory(config);
            File.WriteAllText(Path.Combine(config, "config.ini"), "[path]\nwrite-data=__PATH__system-write-data__\n");

            Assert.Equal(Path.Combine(home, "Library", "Application Support", "factorio", "saves"), FilePickerOptions.FactorioSavesFolder(null, home));
        }
            [Theory]
        [InlineData(UiChrome.Kde, false, "This folder doesn’t contain Factorio. Choose the folder that holds bin/x64/factorio.")]
        [InlineData(UiChrome.Gnome, false, "This folder doesn’t contain Factorio. Choose the folder that holds bin/x64/factorio.")]
        [InlineData(UiChrome.Mac, true, "This folder doesn’t contain Factorio. Choose the folder that holds factorio.app.")]
        [InlineData(UiChrome.Kde, true, "This folder doesn’t contain Factorio. Choose the folder that holds factorio.app.")]
        public void TheFactorioInstallPrompt_FollowsTheHost(UiChrome chrome, bool hostIsMac, string expected) {
            using IDisposable scope = Chrome.UseOverride(chrome, hostIsMac);

            Assert.Equal(expected, FailureSentences.NotAFactorioFolder);
        }
    }
}
