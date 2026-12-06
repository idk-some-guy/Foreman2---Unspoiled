using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Foreman.Mac.Kit.Composites;
using Foreman.Mac.Services;
using Foreman.Mac.ViewModels;

namespace Foreman.Mac.Views.Networks {
    internal sealed class NetworkItemBlock : StackPanel {
        private readonly Image icon;
        private readonly TextBlock name;
        private readonly TextBlock trailing;
        private readonly TextBlock loadsValue;
        private readonly TextBlock stationsValue;

        public NetworkItemBlock() {
            Spacing = 0;
            icon = new Image { Width = 16, Height = 16, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
            name = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = FontWeight.SemiBold };
            name.Classes.Add("callout");
            trailing = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text"), VerticalAlignment = VerticalAlignment.Center, FontFeatures = FontFeatureCollection.Parse("tnum") };
            trailing.Classes.Add("caption");
            trailing.Classes.Add("secondary");
            var heading = new Grid { ColumnDefinitions = ColumnDefinitions.Parse("Auto,*,Auto"), ColumnSpacing = 6, Margin = new Thickness(12, 8, 12, 2), Children = { icon, name, trailing } };
            Grid.SetColumn(name, 1);
            Grid.SetColumn(trailing, 2);
            AutomationProperties.SetAccessibilityView(heading, AccessibilityView.Raw);

            loadsValue = Value();
            stationsValue = Value();
            LoadsRow = new FormRow { Theme = NetworkGlyphs.KitTheme("Kit.FormRow"), Label = "Loads", LabelColumn = FormRowLabelColumn.Inspector, Content = loadsValue };
            StationsRow = new FormRow { Theme = NetworkGlyphs.KitTheme("Kit.FormRow"), Label = "Stations", LabelColumn = FormRowLabelColumn.Inspector, Content = stationsValue };
            Children.Add(heading);
            Children.Add(new FormGroup { Theme = NetworkGlyphs.KitTheme("Kit.FormGroup"), Items = { LoadsRow, StationsRow } });
            AutomationProperties.SetControlTypeOverride(this, AutomationControlType.Group);
        }

        public FormRow LoadsRow { get; }
        public FormRow StationsRow { get; }
        public TextBlock NameText => name;
        public TextBlock TrailingText => trailing;
        public bool TrailingIsError { get; private set; }

        private static TextBlock Value() {
            var value = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text"), VerticalAlignment = VerticalAlignment.Center, FontFeatures = FontFeatureCollection.Parse("tnum") };
            value.Classes.Add("callout");
            return value;
        }

        public void Apply(NetworkItemRow row, IImage? image) {
            icon.Source = image;
            name.Text = row.Name;
            trailing.Text = row.Trailing;
            TrailingIsError = row.TrailingIsError;
            if (row.TrailingIsError)
                LiveBrush.Bind(trailing, TextBlock.ForegroundProperty, "Foreman.Color.Error");
            else
                LiveBrush.Bind(trailing, TextBlock.ForegroundProperty, "Foreman.Color.TextSecondary");
            AutomationProperties.SetName(this, row.Spoken);
            LoadsRow.IsVisible = row.ShowsFigures;
            StationsRow.IsVisible = row.ShowsFigures;
            if (!row.ShowsFigures)
                return;
            loadsValue.Text = row.LoadsText;
            LoadsRow.SpokenLabel = row.LoadsSpoken;
            stationsValue.Text = row.StationsText;
            StationsRow.Note = row.FillNote;
            StationsRow.SpokenLabel = row.StationsSpoken;
        }
    }
}
