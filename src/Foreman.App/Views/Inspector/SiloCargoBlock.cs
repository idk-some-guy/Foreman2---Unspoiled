using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Foreman.Kit.Composites;
using Foreman.Kit.Controls;
using Foreman.App.Services;
using Foreman.App.Views;
using Foreman.App.ViewModels;
using Foreman.App.Views.Networks;
using Foreman.Models;
using System;

namespace Foreman.App.Views.Inspector {
    internal sealed class SiloCargoBlock : StackPanel {
        public const double RateWidth = 72;
        public const double ModeWidth = 84;

        private readonly Image icon;
        private bool applying;

        public SiloCargoBlock() {
            Spacing = 0;
            icon = new Image { Width = 16, Height = 16, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
            NameText = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = FontWeight.SemiBold };
            NameText.Classes.Add("callout");
            TrailingText = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text"), VerticalAlignment = VerticalAlignment.Center, FontFeatures = FontFeatureCollection.Parse("tnum") };
            TrailingText.Classes.Add("caption");
            TrailingText.Classes.Add("secondary");
            var heading = new Grid { ColumnDefinitions = ColumnDefinitions.Parse("Auto,*,Auto"), ColumnSpacing = 6, Margin = new Thickness(12, 8, 12, 2), Children = { icon, NameText, TrailingText } };
            Grid.SetColumn(NameText, 1);
            Grid.SetColumn(TrailingText, 2);
            AutomationProperties.SetAccessibilityView(heading, AccessibilityView.Raw);

            RateMode = new Segmented { Theme = NetworkGlyphs.KitTheme("Kit.Segmented"), Width = ModeWidth };
            RateMode.Classes.Add("mini");
            RateMode.Items.Add("Auto");
            RateMode.Items.Add("Manual");
            RateStepper = new Stepper { Theme = NetworkGlyphs.KitTheme("Kit.Stepper"), Width = StepperWidths.Total(RateWidth), Minimum = 0, Maximum = 1_000_000, Decimals = 4, IsVisible = false };
            RateRow = new FormRow {
                Theme = NetworkGlyphs.KitTheme("Kit.FormRow"), Label = "Rate", LabelColumn = FormRowLabelColumn.Inspector,
                Content = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 7, LineSpacing = 6, Children = { RateMode, RateStepper } },
            };

            PerRocketValue = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text"), VerticalAlignment = VerticalAlignment.Center, FontFeatures = FontFeatureCollection.Parse("tnum") };
            PerRocketValue.Classes.Add("callout");
            PerRocketRow = new FormRow { Theme = NetworkGlyphs.KitTheme("Kit.FormRow"), Label = "Per rocket", LabelColumn = FormRowLabelColumn.Inspector, Content = PerRocketValue };

            Children.Add(heading);
            Children.Add(new FormGroup { Theme = NetworkGlyphs.KitTheme("Kit.FormGroup"), Items = { RateRow, PerRocketRow } });
            AutomationProperties.SetControlTypeOverride(this, AutomationControlType.Group);

            RateMode.PropertyChanged += (_, e) => {
                if (!applying && e.Property == Segmented.SelectedIndexProperty && Item is { } item)
                    RateChosen?.Invoke(this, (item, RateMode.SelectedIndex));
            };
            RateStepper.PropertyChanged += (_, e) => {
                if (!applying && e.Property == Stepper.ValueProperty && Item is { } item)
                    RateCommitted?.Invoke(this, (item, RateStepper.Value));
            };
        }

        public ItemQualityPair? Item { get; private set; }
        public TextBlock NameText { get; }
        public TextBlock TrailingText { get; }
        public Segmented RateMode { get; }
        public Stepper RateStepper { get; }
        public FormRow RateRow { get; }
        public FormRow PerRocketRow { get; }
        public TextBlock PerRocketValue { get; }

        public event EventHandler<(ItemQualityPair Item, int Index)>? RateChosen;
        public event EventHandler<(ItemQualityPair Item, double Value)>? RateCommitted;

        public void Apply(SiloCargoRow row, IImage? image) {
            applying = true;
            try {
                Item = row.Item;
                icon.Source = image;
                NameText.Text = row.Name;
                TrailingText.Text = row.Trailing;
                RateMode.SelectedIndex = row.RateIndex;
                RateStepper.IsVisible = row.RateIndex == 1;
                RateStepper.Value = row.ManualValue;
                PerRocketValue.Text = row.PerRocket;
                PerRocketRow.Note = row.PerRocketNote;
                PerRocketRow.SpokenLabel = row.PerRocketSpoken;
                AutomationProperties.SetName(this, row.Spoken);
                AutomationProperties.SetName(RateMode, row.RateName);
                AutomationProperties.SetName(RateStepper, row.ManualName);
                RateRow.SpokenLabel = row.RateName;
            } finally {
                applying = false;
            }
        }
    }
}
