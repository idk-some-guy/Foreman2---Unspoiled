using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Styling;
using Avalonia.Media;
using Foreman.App.Canvas;
using Foreman.App.Menus;
using Foreman.App.Services;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.Kit.Platform;
using Foreman.Kit.Platform.Linux;
using System;
using System.Linq;

namespace Foreman.App {
    public partial class MainWindow {
        internal const string MainMenuTooltip = "Main Menu (F10)";
        private const double GraphNameMaxWidth = 200;
        private const double MainBarHeight = 52;
        private const double SecondaryBarHeight = 46;

        private HeaderBar? headerBar;
        private Button? graphNameButton;
        private TextBlock? graphNameText;
        private TextBlock? graphEditedText;
        private ToolbarItem? mainMenuItem;
        private StackPanel? headerEndStack;
        private Grid titleBarRow = null!;
        private Grid menuBarHost = null!;
        private Panel menuBarSolveSlot = null!;
        private Border canvasSolveCapsule = null!;
        private ToolbarItem? loadItem;
        private double linuxBarHeight = MainBarHeight;
        private NativeMenuPopup? openPopup;

        internal HeaderBar? MainHeaderBar => headerBar;
        internal Button? GraphNameButton => graphNameButton;
        internal ToolbarItem? MainMenuItem => mainMenuItem;
        internal ToolbarItem? LoadItem => loadItem;
        internal Panel MenuBarSolveSlot => menuBarSolveSlot;
        internal Border CanvasSolveCapsule => canvasSolveCapsule;
        internal MenuBarRow? MenuBarRowControl => menuBarRow;
        internal Grid TitleBarRowControl => titleBarRow;
        internal NativeMenuPopup? OpenPopup => openPopup;
        internal bool IsToolbarShown => showToolbar || searchRevealsToolbar;

        private static string Accel(MenuCommand command) =>
            Accelerators.For(command, Chrome.Current) is { Count: > 0 } gestures ? ShortcutText.Format(gestures[0], Chrome.Current) : "";

        private void FindFrameParts() {
            titleBarRow = this.FindControl<Grid>("TitleBarRow")!;
            menuBarHost = this.FindControl<Grid>("MenuBarHost")!;
            menuBarSolveSlot = this.FindControl<Panel>("MenuBarSolveSlot")!;
            canvasSolveCapsule = this.FindControl<Border>("CanvasSolveCapsule")!;
        }

        private void InstallFrame() {
            UiChrome chrome = Chrome.Current;
            if (chrome == UiChrome.Mac)
                return;
            canvasSolveCapsule.Padding = new Thickness(CapsuleSpace("Foreman.Space.CapsuleLeading"), 0, CapsuleSpace("Foreman.Space.CapsuleTrailing"), 0);
            canvasSolveCapsule.Bind(Border.BackgroundProperty, this.GetResourceObservable("Foreman.Color.PopoverMaterial", value => value is Color color ? new SolidColorBrush(color) : value as IBrush));
            canvasSolveCapsule.Bind(Border.CornerRadiusProperty, this.GetResourceObservable("Foreman.Size.ControlHeightRegular", value => new CornerRadius(value is double height ? height / 2 : 0)));
            canvasSolveCapsule.Bind(Layoutable.HeightProperty, this.GetResourceObservable("Foreman.Size.ControlHeightRegular", value => value as double?));
            toolbar.Margin = new Thickness(0);
            titleBarSolveStatus.Margin = new Thickness(0);
            titleBarSolveStatus.HorizontalAlignment = HorizontalAlignment.Center;
            mainMenuItem = BuildMainMenuItem();
            if (chrome == UiChrome.Gnome)
                InstallGnomeFrame();
            else
                InstallKdeFrame();
            ApplyDocumentTitle();
            ApplyToolbarShown();
        }

        private double CapsuleSpace(string key) => this.TryFindResource(key, ActualThemeVariant, out object? value) && value is double space ? space : 0;

        private void InstallKdeFrame() {
            ExtendClientAreaToDecorationsHint = false;
            WindowDecorations = WindowDecorations.Full;
            Grid.SetRow(menuBarHost, 0);
            Grid.SetRow(titleBarRow, 1);
            titleBarRow.Bind(Layoutable.HeightProperty, new DynamicResourceExtension("Foreman.Size.ToolbarRowHeight"));
            titleBarRow.ColumnDefinitions = ColumnDefinitions.Parse("*,Auto");
            titleBarTitle.IsVisible = false;
            Grid.SetColumn(mainMenuItem!, 1);
            mainMenuItem!.Margin = new Thickness(0, 0, 12, 0);
            titleBarRow.Children.Add(mainMenuItem);
        }

        private void InstallGnomeFrame() {
            ExtendClientAreaToDecorationsHint = true;
            WindowDecorations = Chrome.HostIsMac ? WindowDecorations.None : WindowDecorations.BorderOnly;
            titleBarRow.ClearValue(Layoutable.HeightProperty);
            titleBarRow.Children.Remove(toolbar);
            titleBarRow.Children.Remove(titleBarSolveStatus);
            titleBarTitle.IsVisible = false;
            headerBar = this.FindControl<HeaderBar>("MainHeaderBar")!;
            headerBar.IsVisible = true;
            headerBar.Layout = ButtonLayout.Current;
            graphNameButton = BuildGraphNameButton();
            headerEndStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            headerEndStack.Children.Add(titleBarSolveStatus);
            headerEndStack.Children.Add(mainMenuItem!);
            headerBar.EndContent = headerEndStack;
            MainMenuRequested += (_, _) => ShowPopup(Menus.MainMenu, mainMenuItem!, PlacementMode.BottomEdgeAlignedRight);
        }

        private ToolbarItem BuildMainMenuItem() {
            var item = new ToolbarItem {
                Name = "MainMenuButton",
                Theme = KitTheme("Kit.ToolbarItem"),
                Glyph = Application.Current!.TryGetResource("Kit.Glyph.Menu.20", null, out object? glyph) ? glyph as Geometry : null,
                AutomationName = "Main Menu",
                Tooltip = MainMenuTooltip,
                VerticalAlignment = VerticalAlignment.Center,
                IsVisible = Chrome.Current == UiChrome.Gnome,
            };
            item.Classes.Add("icon-only");
            item.Bind(Layoutable.WidthProperty, new DynamicResourceExtension("Foreman.Size.ToolbarItemIconOnlyWidth"));
            item.Click += (_, _) => ShowPopup(Menus.MainMenu, item, PlacementMode.BottomEdgeAlignedRight);
            return item;
        }

        private Button BuildGraphNameButton() {
            graphNameText = new TextBlock { Name = "GraphNameText", Theme = KitTheme("Kit.Text"), Classes = { "headline", "middle-ellipsis" }, TextWrapping = TextWrapping.NoWrap, HorizontalAlignment = HorizontalAlignment.Left };
            graphEditedText = new TextBlock { Name = "GraphEditedText", Theme = KitTheme("Kit.Text"), Classes = { "caption", "secondary" }, Text = "Edited", IsVisible = false };
            var disclosure = new Path { Data = Application.Current!.TryGetResource("Kit.Glyph.Disclosure.12", null, out object? geometry) ? geometry as Geometry : null, Width = 12, Height = 12, Stretch = Stretch.None, RenderTransformOrigin = RelativePoint.Center, RenderTransform = new RotateTransform(90) };
            disclosure.Bind(Shape.FillProperty, this.GetResourceObservable("Foreman.Color.TextSecondary", value => value is Color color ? new SolidColorBrush(color) : value as IBrush));
            var button = new Button {
                Name = "GraphNameButton",
                Theme = (ControlTheme)Resources["Foreman.GraphNameButton"]!,
                Margin = new Thickness(12, 0, 16, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Content = new StackPanel {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children = {
                        new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { graphNameText, graphEditedText } },
                        new Viewbox { Width = 10, Height = 10, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, Child = disclosure },
                    },
                },
            };
            graphNameText.MaxWidth = GraphNameMaxWidth * WindowScaler.CurrentScale;
            EventHandler rescale = (_, _) => graphNameText.MaxWidth = GraphNameMaxWidth * WindowScaler.CurrentScale;
            WindowScaler.Rescaled += rescale;
            Closed += (_, _) => WindowScaler.Rescaled -= rescale;
            button.Click += (_, _) => ShowPopup(Menus.GraphMenu, button, PlacementMode.BottomEdgeAlignedLeft);
            return button;
        }

        private void ApplyDocumentTitle() {
            if (Chrome.Current == UiChrome.Mac) {
                toolbar.Title = ViewModel.DocumentTitle;
                return;
            }
            string name = ViewModel.DocumentTitle;
            if (graphNameText is not null) {
                graphNameText.Text = name;
                graphEditedText!.IsVisible = ViewModel.IsDirty;
                AutomationProperties.SetName(graphNameButton!, $"{name}, graph menu");
            }
            if (headerBar is not null) {
                bool titled = !IsToolbarShown;
                headerBar.Title = titled ? name : null;
                headerBar.Subtitle = titled ? ViewModel.EditedSubtitle : null;
            }
        }

        private void ConfigureLoadSplit(ToolbarItem item) {
            loadItem = item;
            if (Chrome.Current != UiChrome.Gnome)
                return;
            item.AutomationName = "Open";
            item.TrailingWidth = 14;
            item.TrailingName = "Recent graphs";
            item.TrailingClicked += (_, _) => ShowPopup(Menus.LoadMenu, item, PlacementMode.BottomEdgeAlignedLeft);
        }

        private void ShowPopup(NativeMenu? menu, Control anchor, PlacementMode placement) {
            if (menu is null)
                return;
            openPopup?.Menu.Close();
            RefreshMenuTree(menu);
            openPopup = NativeMenuPopup.Show(menu, anchor, placement, OnMenuBarSubmenuOpening);
        }

        private void RefreshMenuTree(NativeMenu menu) {
            RefreshMenuState(menu);
            foreach (NativeMenu submenu in menu.Items.OfType<NativeMenuItem>().Select(i => i.Menu).OfType<NativeMenu>())
                RefreshMenuTree(submenu);
        }

        private void ApplyLinuxToolbarShown(bool shown) {
            UiChrome chrome = Chrome.Current;
            double target = chrome == UiChrome.Gnome ? (shown ? MainBarHeight : SecondaryBarHeight) : (shown ? MainBarHeight : 0);
            double growth = linuxBarHeight - target;
            if (growth != 0 && GraphCanvas.Bounds.Height > 0) {
                Viewport viewport = GraphCanvas.Viewport;
                viewport.ViewOffset = new System.Drawing.Point(viewport.ViewOffset.X, viewport.ViewOffset.Y + (int)Math.Round(growth / 2 / viewport.ViewScale));
                GraphCanvas.RequestRedraw();
            }
            linuxBarHeight = target;
            toolbar.IsVisible = shown;
            if (chrome == UiChrome.Gnome) {
                ExtendClientAreaTitleBarHeightHint = target;
                headerBar!.Kind = shown ? HeaderBarKind.Main : HeaderBarKind.Secondary;
                headerBar.StartContent = shown ? graphNameButton : null;
                headerBar.CenterContent = shown ? toolbar : null;
            } else {
                titleBarRow.IsVisible = shown;
            }
            if (titleBarSolveStatus is not null) {
                titleBarSolveStatus.IsVisible = !shown;
                (shown ? titleBarSolveStatus : toolbar.ZoomStepper.SolveStatus).IsErrorPopoverOpen = false;
                PlaceSolveStatus(shown);
            }
            ApplyDocumentTitle();
            ApplyMainMenuItemVisibility();
        }

        private void PlaceSolveStatus(bool toolbarShown) {
            if (Chrome.Current != UiChrome.Kde) {
                canvasSolveCapsule.IsVisible = false;
                return;
            }
            DetachSolveStatus();
            bool menuBarShown = menuBarRow is { IsVisible: true };
            if (toolbarShown) {
                menuBarSolveSlot.IsVisible = false;
                canvasSolveCapsule.IsVisible = false;
            } else if (menuBarShown) {
                menuBarSolveSlot.Children.Add(titleBarSolveStatus);
                menuBarSolveSlot.IsVisible = true;
                canvasSolveCapsule.IsVisible = false;
            } else {
                canvasSolveCapsule.Child = titleBarSolveStatus;
                canvasSolveCapsule.IsVisible = true;
                menuBarSolveSlot.IsVisible = false;
            }
        }

        private void DetachSolveStatus() {
            if (titleBarSolveStatus.Parent is Panel panel)
                panel.Children.Remove(titleBarSolveStatus);
            else if (titleBarSolveStatus.Parent is Border border)
                border.Child = null;
        }

        private void ApplyMainMenuItemVisibility() {
            if (mainMenuItem is null || Chrome.Current != UiChrome.Kde)
                return;
            mainMenuItem.IsVisible = !showMenubar;
        }
    }
}
