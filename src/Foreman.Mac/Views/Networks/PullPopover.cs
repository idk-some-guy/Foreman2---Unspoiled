using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Foreman.Models;
using Foreman.Mac.Kit.Composites;
using System;
using System.Collections.Generic;

namespace Foreman.Mac.Views.Networks {
    internal sealed record PullChoice(ItemQualityPair Item, string Name, string Rate, string SpokenRate, IImage? Icon);

    internal sealed class PullPopover {
        public const double Width = 236;
        public const int Columns = 6;
        public const int MaxRows = 4;

        private readonly string network;
        private readonly IReadOnlyList<PullChoice> choices;

        public PullPopover(string network, IReadOnlyList<PullChoice> choices) {
            this.network = network;
            this.choices = choices;
            string title = $"Pull from {network}";

            Title = new TextBlock { Theme = KitTheme("Kit.Text"), Classes = { "headline" }, Text = title };
            Grid = new PickGrid { Theme = KitTheme("Kit.PickGrid"), IsChoiceMode = true, NamesSlots = false, Columns = Columns, GroupLabel = title };
            foreach (PullChoice choice in choices)
                Grid.Slots.Add(new PickSlot { Icon = choice.Icon, Name = choice.Name, SpokenName = $"{choice.Name}, {choice.SpokenRate}" });
            Scroll = new ScrollViewer {
                Content = Grid,
                MaxHeight = MaxRows * Pitch(),
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            };
            Caption = new TextBlock { Theme = KitTheme("Kit.Text"), Classes = { "caption", "tertiary" }, TextWrapping = TextWrapping.Wrap };

            var content = new Border { Padding = new Thickness(12), Child = new StackPanel { Spacing = 8, Children = { Title, Scroll, Caption } } };
            AutomationProperties.SetName(content, title);
            Frame = new PopoverFrame { Name = "PullPopover", Theme = KitTheme("Kit.PopoverFrame"), Content = content, PanelWidth = Width };

            Grid.PropertyChanged += (_, e) => {
                if (e.Property == PickGrid.FocusedIndexProperty)
                    UpdateCaption();
            };
            Grid.ChooseRequested += (_, index) => Choose(index);
            UpdateCaption();
        }

        public PopoverFrame Frame { get; }
        public PickGrid Grid { get; }
        public TextBlock Title { get; }
        public TextBlock Caption { get; }
        public ScrollViewer Scroll { get; }

        public event EventHandler<ItemQualityPair>? ItemChosen;

        public void Open(Control anchor) {
            Frame.Anchor = anchor;
            Frame.IsOpen = true;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => {
                if (Frame.IsOpen && Grid.IsVisible)
                    Grid.Focus(NavigationMethod.Tab);
            });
        }

        private void Choose(int index) {
            if (index < 0 || index >= choices.Count)
                return;
            ItemQualityPair item = choices[index].Item;
            Frame.IsOpen = false;
            ItemChosen?.Invoke(this, item);
        }

        private void UpdateCaption() {
            if (choices.Count == 0) {
                Caption.Text = $"Nothing on {network} yet. Link an item into one of its nodes first.";
                return;
            }
            PullChoice shown = choices[Math.Clamp(Grid.FocusedIndex, 0, choices.Count - 1)];
            Caption.Text = $"{shown.Name} · {shown.Rate} on the network";
        }

        private static double Pitch() {
            double cell = Application.Current!.TryGetResource("Foreman.Size.PickCell", null, out object? size) && size is double number ? number : 26;
            double gap = Application.Current.TryGetResource("Foreman.Thickness.PickCellGap", null, out object? margin) && margin is Thickness thickness ? thickness.Top + thickness.Bottom : 5;
            return cell + gap;
        }

        private static ControlTheme KitTheme(string key) {
            Application.Current!.TryGetResource(key, null, out object? theme);
            return theme as ControlTheme ?? throw new InvalidOperationException($"PullPopover: kit theme '{key}' not found.");
        }
    }
}
