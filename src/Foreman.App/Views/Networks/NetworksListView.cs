using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Foreman.Graph;
using Foreman.App.Canvas;
using Foreman.App.Menus;
using Foreman.Kit.Platform;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.App.Services;
using Foreman.App.ViewModels;
using Foreman.Models.Networks;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Foreman.App.Views.Networks {
    public sealed class NetworksListView : UserControl, IDisposable {
        private const int MaxRows = 8;
        private const double RowHeight = 28;
        public const string Caption = "Select a node to edit its recipe, building and modules.";

        private readonly StackPanel root = new() { Name = "NetworksListRoot" };
        private readonly ListBox list;
        private readonly StatePanel emptyState;
        private readonly MenuButton addButton;
        private readonly Button removeButton;
        private readonly TextBlock renameError;
        private NetworksListViewModel? viewModel;
        private IProductionGraphSession? boundSession;
        private Network? renaming;
        private TextBox? renameBox;

        public event EventHandler<Network>? OpenRequested;
        public event EventHandler<IReadOnlyList<NodeId>>? SelectNodesRequested;

        internal ListBox List => list;
        internal StatePanel EmptyState => emptyState;
        internal MenuButton AddButton => addButton;
        internal Button RemoveButton => removeButton;
        internal TextBlock RenameError => renameError;
        internal TextBox? RenameBox => renameBox;
        internal NetworksListViewModel? ViewModel => viewModel;
        internal Network? SelectedNetwork => (list.SelectedItem as ListBoxItem)?.Tag is NetworkRow row ? row.Network : null;

        public NetworksListView() {
            AutomationProperties.SetName(root, "Networks");
            list = new ListBox {
                Name = "NetworksListBox", Theme = NetworkGlyphs.KitTheme("Kit.List"), SelectionMode = SelectionMode.Single, Margin = new Thickness(12, 0),
                MaxHeight = MaxRows * RowHeight + 14,
            };
            AutomationProperties.SetName(list, "Networks");
            emptyState = new StatePanel {
                Name = "NetworksEmptyState", Theme = NetworkGlyphs.KitTheme("Kit.StatePanel"), Shape = StatePanelShape.Empty, ForceCompact = true,
                Headline = NetworksListViewModel.EmptyHeadline, Sentence = NetworksListViewModel.EmptySentence, Margin = new Thickness(13, 1), IsVisible = false,
                IsHitTestVisible = false,
            };
            var well = new Panel { Children = { list, emptyState } };

            addButton = new MenuButton {
                Name = "AddNetwork", Theme = NetworkGlyphs.KitTheme("Kit.MenuButton"), Width = 24, Height = 22, Padding = new Thickness(5, 0),
                Glyph = Application.Current!.TryGetResource("Kit.Glyph.Plus.12", null, out object? plus) ? plus as Geometry : null,
            };
            addButton.Classes.Add("glyph-only");
            AutomationProperties.SetName(addButton, "Add network");
            emptyState.ExternalButtons = addButton;
            addButton.ActionItems.Add(new MenuButtonAction { Text = "New Train Network", HasCheckSlot = false, Activate = () => Add(NetworkKind.Train) });
            addButton.ActionItems.Add(new MenuButtonAction { Text = "New Bot Network", HasCheckSlot = false, Activate = () => Add(NetworkKind.Bots) });
            removeButton = new Button {
                Name = "RemoveNetwork", Theme = NetworkGlyphs.KitTheme("Kit.Button"), Width = 24, Height = 22, Padding = new Thickness(0), IsEnabled = false,
                Content = NetworkGlyphs.CreateFilled("Kit.Glyph.Minus.12", "Foreman.Color.TextSecondary"),
            };
            AutomationProperties.SetName(removeButton, "Delete network");
            removeButton.Click += (_, _) => DeleteSelected();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 6, 12, 0), Children = { addButton, removeButton } };

            renameError = new TextBlock { Name = "NetworkRenameError", Theme = NetworkGlyphs.KitTheme("Kit.Text"), Margin = new Thickness(12, 6, 12, 0), TextWrapping = TextWrapping.Wrap, IsVisible = false };
            renameError.Classes.Add("caption");
            LiveBrush.Bind(renameError, TextBlock.ForegroundProperty, "Foreman.Color.Error");

            var group = new InspectorGroup {
                Header = "Networks", Theme = NetworkGlyphs.KitTheme("Kit.InspectorGroup"),
                Content = new StackPanel { Children = { well, buttons, renameError } },
            };
            var caption = new TextBlock { Name = "NetworksCaption", Theme = NetworkGlyphs.KitTheme("Kit.Text"), Text = Caption, Margin = new Thickness(12, 10, 12, 12), TextWrapping = TextWrapping.Wrap };
            caption.Classes.Add("caption");
            caption.Classes.Add("tertiary");
            root.Children.Add(group);
            root.Children.Add(caption);
            Content = new ScrollViewer { Content = root };

            list.SelectionChanged += (_, _) => removeButton.IsEnabled = SelectedNetwork is not null;
            list.KeyDown += OnListKeyDown;
            list.DoubleTapped += (_, e) => {
                if (SelectedNetwork is Network network && renameBox is null)
                    OpenRequested?.Invoke(this, network);
            };
        }

        public void Bind(GraphViewer viewer) {
            if (ReferenceEquals(boundSession, viewer.Session))
                return;
            Unbind();
            boundSession = viewer.Session;
            viewModel = new NetworksListViewModel(viewer.Session);
            viewModel.Refreshed += (_, _) => Apply();
            Apply();
        }

        public void Unbind() {
            viewModel?.Dispose();
            viewModel = null;
            boundSession = null;
            list.Items.Clear();
        }

        public void Dispose() => Unbind();

        public bool FocusList() {
            if (list.SelectedItem is null && list.ItemCount > 0)
                list.SelectedIndex = 0;
            return list.ContainerFromIndex(Math.Max(list.SelectedIndex, 0)) is { } item && item.Focus(NavigationMethod.Tab);
        }

        public void Select(Network network) {
            foreach (ListBoxItem item in list.Items.OfType<ListBoxItem>())
                if (item.Tag is NetworkRow row && ReferenceEquals(row.Network, network))
                    list.SelectedItem = item;
        }

        private void Apply() {
            if (viewModel is null)
                return;
            Network? selected = SelectedNetwork;
            typedRename = renameBox?.Text;
            renameBox = null;
            list.Items.Clear();
            foreach (NetworkRow row in viewModel.Rows)
                list.Items.Add(ItemFor(row));
            if (selected is not null)
                Select(selected);
            list.MinHeight = viewModel.IsEmpty ? 118 : 0;
            emptyState.IsVisible = viewModel.IsEmpty;
            removeButton.IsEnabled = SelectedNetwork is not null;
            typedRename = null;
        }

        private string? typedRename;

        private ListBoxItem ItemFor(NetworkRow row) {
            var glyph = NetworkGlyphs.Create(NetworkGlyphs.KindKey(row.IsTrain, 16), "Foreman.Color.TextSecondary");
            var name = new TextBlock { Name = "NetworkRowName", Theme = NetworkGlyphs.KitTheme("Kit.Text"), Text = row.Name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            var trailing = new TextBlock { Name = "NetworkRowTrailing", Theme = NetworkGlyphs.KitTheme("Kit.Text"), Text = row.Trailing, FontFeatures = FontFeatureCollection.Parse("tnum"), VerticalAlignment = VerticalAlignment.Center };
            trailing.Classes.Add("caption");
            trailing.Classes.Add("tertiary");
            var grid = new Grid { ColumnDefinitions = ColumnDefinitions.Parse("Auto,*,Auto"), ColumnSpacing = 8, Background = Brushes.Transparent };
            Grid.SetColumn(name, 1);
            Grid.SetColumn(trailing, 2);
            grid.Children.Add(glyph);
            grid.Children.Add(name);
            grid.Children.Add(trailing);
            var item = new ListBoxItem { Theme = NetworkGlyphs.KitTheme("Kit.ListBoxItem"), Height = RowHeight, Content = grid, Tag = row };
            AutomationProperties.SetName(item, row.Spoken);
            item.ContextMenu = ContextMenuFor(row.Network);
            if (renaming is not null && ReferenceEquals(renaming, row.Network))
                StartEditing(item, grid, name, row);
            return item;
        }

        private Avalonia.Controls.ContextMenu ContextMenuFor(Network network) => ElementMenus.Build([
            MenuEntry.Item("Open Network", () => OpenRequested?.Invoke(this, network)),
            MenuEntry.Item("Rename", () => BeginRename(network)),
            MenuEntry.Item("Select Nodes", () => SelectNodesRequested?.Invoke(this, viewModel?.MemberIds(network) ?? [])),
            MenuEntry.Divider,
            MenuEntry.Item("Delete Network…", () => Async.Fire(DeleteAsync(network), nameof(DeleteAsync))),
        ]);

        private void Add(NetworkKind kind) {
            if (viewModel is null)
                return;
            Network network = viewModel.AddNetwork(kind);
            Select(network);
            BeginRename(network);
        }

        public void BeginRename(Network network) {
            if (viewModel is null)
                return;
            renaming = network;
            Apply();
        }

        private void StartEditing(ListBoxItem item, Grid grid, TextBlock name, NetworkRow row) {
            var box = new TextBox { Name = "NetworkRename", Theme = NetworkGlyphs.KitTheme("Kit.TextField"), Text = typedRename ?? row.Name, Height = 22, VerticalAlignment = VerticalAlignment.Center };
            bool restored = typedRename is not null;
            AutomationProperties.SetName(box, "Network name");
            Grid.SetColumn(box, 1);
            name.IsVisible = false;
            grid.Children.Add(box);
            renameBox = box;
            box.AddHandler(InputElement.KeyDownEvent, OnRenameKeyDown, RoutingStrategies.Tunnel);
            box.LostFocus += (_, _) => {
                if (ReferenceEquals(renameBox, box))
                    CommitRename(restoreOnError: true);
            };
            box.AttachedToVisualTree += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => {
                box.Focus(NavigationMethod.Tab);
                if (restored)
                    box.CaretIndex = box.Text?.Length ?? 0;
                else
                    box.SelectAll();
            });
        }

        private void OnRenameKeyDown(object? sender, KeyEventArgs e) {
            if (e.Key == Key.Enter) {
                CommitRename(restoreOnError: false);
                e.Handled = true;
            } else if (e.Key == Key.Escape) {
                EndRename();
                e.Handled = true;
            }
        }

        private void CommitRename(bool restoreOnError) {
            if (renaming is not Network network || renameBox is not TextBox box || viewModel is null)
                return;
            string? error = viewModel.Rename(network, box.Text ?? "");
            if (error is not null && !restoreOnError) {
                renameError.Text = error;
                renameError.IsVisible = true;
                return;
            }
            EndRename();
        }

        private void EndRename() {
            Network? network = renaming;
            renaming = null;
            renameBox = null;
            renameError.IsVisible = false;
            Apply();
            if (network is not null) {
                Select(network);
                list.Focus(NavigationMethod.Tab);
            }
        }

        private void OnListKeyDown(object? sender, KeyEventArgs e) {
            if (renameBox is not null || SelectedNetwork is not Network network)
                return;
            if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None) {
                BeginRename(network);
                e.Handled = true;
            } else if (LocalChords.OpenNetwork(Chrome.Current).Any(g => g.Key == e.Key && g.KeyModifiers == e.KeyModifiers)) {
                OpenRequested?.Invoke(this, network);
                e.Handled = true;
            } else if (Chrome.Current != UiChrome.Mac && ((e.Key == Key.Apps && e.KeyModifiers == KeyModifiers.None) || (e.Key == Key.F10 && e.KeyModifiers == KeyModifiers.Shift))
                && list.SelectedItem is ListBoxItem { ContextMenu: { } menu } row) {
                menu.Open(row);
                e.Handled = true;
            } else if (e.Key is Key.Delete or Key.Back && e.KeyModifiers == KeyModifiers.None) {
                DeleteSelected();
                e.Handled = true;
            }
        }

        private void DeleteSelected() {
            if (SelectedNetwork is Network network)
                Async.Fire(DeleteAsync(network), nameof(DeleteAsync));
        }

        internal async Task DeleteAsync(Network network) {
            if (viewModel is null)
                return;
            (int nodes, int links) = viewModel.Contents(network);
            if (nodes > 0) {
                if (TopLevel.GetTopLevel(this) is not Window window)
                    return;
                if (!await Dialogs.ShowDestructiveConfirmAsync(window, NetworksListViewModel.DeleteHeadline(network), NetworksListViewModel.DeleteMessage(nodes, links), "_Delete").ConfigureAwait(true))
                    return;
            }
            viewModel.Delete(network);
        }
    }
}
