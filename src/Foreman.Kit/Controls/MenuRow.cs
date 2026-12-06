using Avalonia.Media;
using System;

namespace Foreman.Kit.Controls {
    public sealed class MenuRow {
        public required string Text { get; init; }
        public bool IsChecked { get; set; }
        public bool HasCheckSlot { get; init; } = true;
        public bool AnnouncesCheckedState { get; init; }
        public string? HelpText { get; init; }
        public string? Shortcut { get; init; }
        public bool IsSeparator { get; init; }
        public bool IsEnabled { get; init; } = true;
        public bool KeepOpenOnActivate { get; init; }
        public Action? Activate { get; init; }
        public IImage? Icon { get; init; }
        public FontFamily? FontFamily { get; init; }

        public static MenuRow Separator() => new() { Text = "", IsSeparator = true, HasCheckSlot = false, IsEnabled = false };
    }
}
