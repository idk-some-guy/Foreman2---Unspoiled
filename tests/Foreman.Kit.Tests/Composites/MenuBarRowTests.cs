using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.Kit.Composites;
using Foreman.Kit.Platform;
using Foreman.Kit.Tests.support;
using System;
using System.Linq;
using Xunit;

namespace Foreman.Kit.Tests.Composites {
    public class MenuBarRowTests {
        private sealed class Rig : IDisposable {
            private readonly KitFixture fixture = new();
            private readonly IDisposable chrome = Chrome.UseOverride(UiChrome.Kde, false);
            private readonly ResourceInclude linux = new(new Uri("avares://Foreman.Kit/")) { Source = new Uri("avares://Foreman.Kit/Themes/Tokens.Linux.axaml") };

            public Rig() {
                Application.Current!.Resources.MergedDictionaries.Add(linux);
                ChromeClasses.Apply(fixture.Window);
                var file = new NativeMenu {
                    Items = {
                        new NativeMenuItem("_Save") { Gesture = new KeyGesture(Key.S, KeyModifiers.Control), Command = new Stub() },
                        new NativeMenuItem("Save _As") { Gesture = new KeyGesture(Key.S, KeyModifiers.Control | KeyModifiers.Shift), Command = new Stub() },
                    },
                };
                var edit = new NativeMenu { Items = { new NativeMenuItem("_Copy") { Command = new Stub() } } };
                Row = new MenuBarRow {
                    Theme = (Avalonia.Styling.ControlTheme)Application.Current.FindResource("Kit.MenuBarRow")!,
                    Menu = new NativeMenu { Items = { new NativeMenuItem("_File") { Menu = file }, new NativeMenuItem("_Edit") { Menu = edit } } },
                };
                fixture.Window.Content = Row;
                Dispatcher.UIThread.RunJobs();
            }

            public Window Window => fixture.Window;
            public MenuBarRow Row { get; }
            public MenuItem[] TopItems => [.. Row.GetVisualDescendants().OfType<Menu>().Single().Items.OfType<MenuItem>()];

            public void Dispose() {
                Application.Current!.Resources.MergedDictionaries.Remove(linux);
                chrome.Dispose();
                fixture.Dispose();
            }
        }

        private sealed class Stub : System.Windows.Input.ICommand {
            public event EventHandler? CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object? parameter) => true;
            public void Execute(object? parameter) { }
        }

        private static Color ColorOf(IBrush? brush) => ((ISolidColorBrush)brush!).Color;

        [AvaloniaFact]
        public void RowIs26HighWithTheTitlebarBackgroundAndABottomBorder() {
            using var rig = new Rig();
            Assert.Equal(26, rig.Row.Bounds.Height);
            Border border = rig.Row.GetVisualDescendants().OfType<Border>().First();
            Assert.Equal(new Thickness(0, 0, 0, 1), border.BorderThickness);
            Assert.True(Application.Current!.TryGetResource("Foreman.Color.TitlebarBackground", rig.Window.ActualThemeVariant, out object? expected));
            Assert.Equal((Color)expected!, ColorOf(border.Background));
        }

        [AvaloniaFact]
        public void ItemsUseCalloutTypeAndPadding() {
            using var rig = new Rig();
            MenuItem file = rig.TopItems[0];
            Assert.Equal(12, file.FontSize);
            Assert.Equal(FontWeight.Normal, file.FontWeight);
            Assert.Equal(new Thickness(8, 2), file.Padding);
            Assert.Equal(new CornerRadius(4), file.CornerRadius);
        }

        [AvaloniaFact]
        public void AnOpenItemUsesTheAccentFill() {
            using var rig = new Rig();
            MenuItem file = rig.TopItems[0];
            file.Open();
            Dispatcher.UIThread.RunJobs();
            Assert.True(file.IsSubMenuOpen);
            Assert.True(Application.Current!.TryGetResource("Foreman.Color.Accent", rig.Window.ActualThemeVariant, out object? accent));
            Assert.True(Application.Current.TryGetResource("Foreman.Color.TextOnAccent", rig.Window.ActualThemeVariant, out object? onAccent));
            Border root = file.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_LayoutRoot");
            Assert.Equal((Color)accent!, ColorOf(root.Background));
            Assert.Equal((Color)onAccent!, ColorOf(file.GetVisualDescendants().OfType<ContentPresenter>().Single(p => p.Name == "PART_HeaderPresenter").Foreground));
        }

        [AvaloniaFact]
        public void ExportedHidesTheRow() {
            using var rig = new Rig();
            Assert.True(rig.Row.IsVisible);
            rig.Row.IsExported = true;
            Assert.False(rig.Row.IsVisible);
            rig.Row.IsExported = false;
            Assert.True(rig.Row.IsVisible);
        }

        [AvaloniaFact]
        public void ShortcutColumnShowsTheFormattedGesture() {
            using var rig = new Rig();
            rig.TopItems[0].Open();
            Dispatcher.UIThread.RunJobs();
            string[] shortcuts = [.. rig.TopItems[0].Items.OfType<MenuItem>().SelectMany(i => i.GetVisualDescendants().OfType<TextBlock>()).Where(t => t.Name == "ShortcutText").Select(t => t.Text!)];
            Assert.Equal(["Ctrl+S", "Ctrl+Shift+S"], shortcuts);
        }

        [AvaloniaFact]
        public void OpenFirstMenuOpensTheFirstSubmenu() {
            using var rig = new Rig();
            rig.Row.OpenFirstMenu();
            Dispatcher.UIThread.RunJobs();
            Assert.True(rig.TopItems[0].IsSubMenuOpen);
            Assert.False(rig.TopItems[1].IsSubMenuOpen);
        }

        [AvaloniaFact]
        public void AltFOpensTheFileMenu() {
            using var rig = new Rig();
            rig.Window.KeyPress(Key.F, RawInputModifiers.Alt, PhysicalKey.F, "f");
            rig.Window.KeyRelease(Key.F, RawInputModifiers.Alt, PhysicalKey.F, "f");
            Dispatcher.UIThread.RunJobs();
            Assert.True(rig.TopItems[0].IsSubMenuOpen);
        }

        [AvaloniaFact]
        public void ARebuiltMenuReplacesTheItems() {
            using var rig = new Rig();
            rig.Row.Menu = new NativeMenu { Items = { new NativeMenuItem("_Only") { Menu = [new NativeMenuItem("x")] } } };
            Dispatcher.UIThread.RunJobs();
            Assert.Single(rig.TopItems);
        }

        [AvaloniaFact]
        public void ADisabledNativeItemDisablesTheRowItem() {
            using var rig = new Rig();
            NativeMenuItem save = rig.Row.Menu!.Items.OfType<NativeMenuItem>().First().Menu!.Items.OfType<NativeMenuItem>().First();
            rig.TopItems[0].Open();
            Dispatcher.UIThread.RunJobs();
            MenuItem row = rig.TopItems[0].Items.OfType<MenuItem>().First();
            save.IsEnabled = false;
            Assert.False(row.IsEnabled);
            save.IsEnabled = true;
            Assert.True(row.IsEnabled);
        }
    }
}
