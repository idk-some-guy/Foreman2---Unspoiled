using Avalonia.Platform.Storage;
using Foreman.App.Views.Sheets;
using Foreman.DataCaching;
using Foreman.Kit.Platform;
using System;
using System.Threading.Tasks;

namespace Foreman.App.Services {
    internal static class FilePickerOptions {
        private static FilePickerFileType ForemanFiles => new("Foreman files") { Patterns = ["*.fjson"] };

        internal static async Task<FilePickerOpenOptions> OpenGraphAsync(Func<Uri, Task<IStorageFolder?>> folderAt) => new() {
            Title = "Open Graph",
            AllowMultiple = false,
            SuggestedStartLocation = await folderAt(new Uri(AppPaths.SavedGraphsDirectory)).ConfigureAwait(true),
            FileTypeFilter = [ForemanFiles],
        };

        internal static async Task<FilePickerOpenOptions> ImportGraphAsync(Func<Uri, Task<IStorageFolder?>> folderAt) => new() {
            Title = "Import Graph",
            AllowMultiple = false,
            SuggestedStartLocation = await folderAt(new Uri(AppPaths.SavedGraphsDirectory)).ConfigureAwait(true),
            FileTypeFilter = [ForemanFiles],
        };

        internal static async Task<FilePickerSaveOptions> ExportGraphAsync(Func<Uri, Task<IStorageFolder?>> folderAt, string suggestedName) => new() {
            Title = "Export Graph",
            SuggestedFileName = suggestedName,
            DefaultExtension = ".fjson",
            ShowOverwritePrompt = true,
            SuggestedStartLocation = await folderAt(new Uri(AppPaths.SavedGraphsDirectory)).ConfigureAwait(true),
            FileTypeChoices = [ForemanFiles, new FilePickerFileType("All files") { Patterns = ["*.*"] }],
        };

        internal static async Task<FilePickerSaveOptions> ExportImageAsync(Func<Uri, Task<IStorageFolder?>> folderAt) => new() {
            Title = ImageExportSheet.SavePanelTitle,
            SuggestedFileName = "Foreman Production Flowchart.png",
            DefaultExtension = "png",
            ShowOverwritePrompt = true,
            SuggestedStartLocation = await folderAt(new Uri(AppPaths.ExportedGraphsDirectory)).ConfigureAwait(true),
            FileTypeChoices = [new FilePickerFileType("PNG files") { Patterns = ["*.png"] }],
        };

        internal static async Task<FilePickerOpenOptions> ChooseFactorioSaveAsync(Func<Uri, Task<IStorageFolder?>> folderAt, string folder) => new() {
            Title = "Choose a Factorio Save",
            AllowMultiple = false,
            SuggestedStartLocation = string.IsNullOrEmpty(folder) ? null : await folderAt(new Uri(folder)).ConfigureAwait(true),
            FileTypeFilter = [new FilePickerFileType("factorio saves") { Patterns = ["*.zip"] }],
        };

        internal static string FactorioSavesFolder(string? storedLocation, string? home = null) =>
            SaveFileReader.ResolveDefaultSaveFileLocation(storedLocation, home, Chrome.HostIsMac);
    }
}
