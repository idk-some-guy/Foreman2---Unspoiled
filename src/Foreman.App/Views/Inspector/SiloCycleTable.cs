using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Foreman.App.Services;
using Foreman.App.ViewModels;
using Foreman.App.Views.Networks;
using System.Collections.Generic;

namespace Foreman.App.Views.Inspector {
    internal sealed class SiloCycleRowView : Grid {
        public SiloCycleRowView(bool total) {
            ColumnDefinitions = ColumnDefinitions.Parse("*,Auto");
            ColumnSpacing = 12;
            Margin = new Thickness(12, 4);
            Label = Text("callout", total);
            Sub = Text("caption tertiary", false);
            Sub.TextWrapping = TextWrapping.Wrap;
            Value = Text("callout", total);
            Value.FontFeatures = FontFeatureCollection.Parse("tnum");
            Value.VerticalAlignment = VerticalAlignment.Top;
            var left = new StackPanel { Spacing = 1, Children = { Label, Sub } };
            SetColumn(Value, 1);
            Children.Add(left);
            Children.Add(Value);
            AutomationProperties.SetControlTypeOverride(this, AutomationControlType.DataItem);
            AutomationProperties.SetAccessibilityView(left, AccessibilityView.Raw);
            AutomationProperties.SetAccessibilityView(Value, AccessibilityView.Raw);
        }

        public TextBlock Label { get; }
        public TextBlock Sub { get; }
        public TextBlock Value { get; }

        private static TextBlock Text(string classes, bool semibold) {
            var text = new TextBlock { Theme = NetworkGlyphs.KitTheme("Kit.Text") };
            foreach (string name in classes.Split(' '))
                text.Classes.Add(name);
            if (semibold)
                text.FontWeight = FontWeight.SemiBold;
            return text;
        }

        public void Apply(SiloCycleRow row) {
            Label.Text = row.Label;
            Sub.Text = row.Sub;
            Sub.IsVisible = row.Sub is not null;
            NetworkSegmentView.CrossFadeText(Value, row.Value);
            AutomationProperties.SetName(this, row.Spoken);
        }
    }

    internal sealed class SiloCycleTable : StackPanel {
        public SiloCycleTable() {
            Spacing = 0;
            Rows = [new SiloCycleRowView(false), new SiloCycleRowView(false), new SiloCycleRowView(true)];
            var rule = new Border { Height = 1, Margin = new Thickness(12, 2) };
            rule.Classes.Add("inspector-group-rule");
            LiveBrush.Bind(rule, Border.BackgroundProperty, "Foreman.Color.Border");
            Children.Add(Rows[0]);
            Children.Add(Rows[1]);
            Children.Add(rule);
            Children.Add(Rows[2]);
            AutomationProperties.SetName(this, "Cycle");
            AutomationProperties.SetControlTypeOverride(this, AutomationControlType.DataGrid);
        }

        public IReadOnlyList<SiloCycleRowView> Rows { get; }

        public void Apply(IReadOnlyList<SiloCycleRow> rows) {
            for (int i = 0; i < Rows.Count && i < rows.Count; i++)
                Rows[i].Apply(rows[i]);
        }
    }
}
