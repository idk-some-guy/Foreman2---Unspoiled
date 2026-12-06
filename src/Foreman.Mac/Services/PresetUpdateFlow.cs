using Avalonia.Controls;
using Foreman.DataCaching;
using Foreman.Mac.Views.Sheets;
using System;
using System.Threading.Tasks;

namespace Foreman.Mac.Services {
    internal static class PresetUpdateFlow {
        internal static Func<PresetImportSheet, Task>? SheetStub { get; set; }

        public static async Task<bool> RunAsync(Window owner, Preset preset, Func<PresetImportSheet, Task>? stub = null) {
            var sheet = PresetImportSheet.ForUpdate(preset);

            await ((stub ?? SheetStub)?.Invoke(sheet) ?? SheetHost.For(owner).ShowAsync(sheet)).ConfigureAwait(true);

            if (sheet.ImportStarted)
                GC.Collect();

            return sheet.DialogResultValue == true;
        }
    }
}
