using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Foreman.DataCaching;
using Foreman.Mac.Kit.Composites;
using Foreman.Mac.ViewModels;
using Foreman.Models.Logistics;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using PopUp = Foreman.Mac.Kit.Controls.PopUp;
using Segmented = Foreman.Mac.Kit.Controls.Segmented;

namespace Foreman.Mac.Views.Settings {
    internal sealed class LogisticsDefaultsBinding {
        private const int IconSize = 16;
        private const string None = "None";

        private sealed record Entry(string Name, string FriendlyName, SKBitmap Icon);

        private sealed class Row(PopUp popUp, string property, Func<SettingsViewModel, string?> get, Action<SettingsViewModel, string?> set) {
            public PopUp PopUp { get; } = popUp;
            public string Property { get; } = property;
            public Func<SettingsViewModel, string?> Get { get; } = get;
            public Action<SettingsViewModel, string?> Set { get; } = set;
            public List<Entry> Entries { get; } = [];
            public bool Pulling { get; set; }
        }

        private readonly Segmented fluid;
        private readonly NoticeBlock warning;
        private readonly Row[] rows;
        private readonly Dictionary<SKBitmap, Bitmap> icons = [];
        private SettingsViewModel? viewModel;

        public LogisticsDefaultsBinding(Control pane, NoticeBlock warning, PopUp belt, PopUp inserter, PopUp pump, Segmented fluid) {
            this.warning = warning;
            this.fluid = fluid;
            rows = [
                new Row(belt, nameof(SettingsViewModel.DefaultBelt), vm => vm.DefaultBelt, (vm, v) => vm.DefaultBelt = v),
                new Row(inserter, nameof(SettingsViewModel.DefaultInserter), vm => vm.DefaultInserter, (vm, v) => vm.DefaultInserter = v),
                new Row(pump, nameof(SettingsViewModel.DefaultPump), vm => vm.DefaultPump, (vm, v) => vm.DefaultPump = v),
            ];
            fluid.Items.AddRange(["Pipeline", "Pumped"]);
            foreach (Row row in rows) {
                Row captured = row;
                row.PopUp.PropertyChanged += (_, e) => {
                    if (e.Property == PopUp.SelectedItemProperty && !captured.Pulling)
                        Push(captured);
                };
            }
            pane.DataContextChanged += (_, _) => {
                viewModel?.PropertyChanged -= OnChanged;
                viewModel = pane.DataContext as SettingsViewModel;
                viewModel?.PropertyChanged += OnChanged;
                PublishState();
                foreach (Row row in rows)
                    Pull(row);
            };
        }

        public void Bind(DataCache cache, string? presetName) {
            hasData = cache.HasLogisticsData;
            presetLabel = presetName;
            Load(rows[0], LogisticsMath.BySpeed(cache.Belts.Values).Select(b => new Entry(b.Name, b.FriendlyName, b.Icon)));
            Load(rows[1], LogisticsMath.BySpeed(cache.Inserters.Values).Select(i => new Entry(i.Name, i.FriendlyName, i.Icon)));
            Load(rows[2], LogisticsMath.BySpeed(cache.Pumps.Values).Select(p => new Entry(p.Name, p.FriendlyName, p.Icon)));
            PublishState();
        }

        private bool hasData = true;
        private string? presetLabel;

        private void PublishState() {
            string? sentence = hasData ? null
                : string.Format(DisplayCulture.Format, "“{0}” was made by an older version of Foreman. Import it again from Factorio in Settings > Presets to count belts, inserters and pumps.", presetLabel);
            fluid.IsEnabled = hasData;
            warning.Text = sentence;
            warning.IsVisible = sentence is not null;
            if (viewModel is not null) {
                viewModel.LogisticsDisabled = !hasData;
                viewModel.LogisticsWarning = sentence;
            }
        }

        private void Load(Row row, IEnumerable<Entry> entries) {
            row.Entries.Clear();
            row.Entries.AddRange(entries);
            row.Pulling = true;
            try {
                row.PopUp.Items.Clear();
                row.PopUp.ItemIcons.Clear();
                if (row.Entries.Count == 0) {
                    row.PopUp.Items.Add(None);
                    row.PopUp.Icon = null;
                    row.PopUp.SelectedItem = None;
                    row.PopUp.IsEnabled = false;
                    return;
                }
                row.PopUp.IsEnabled = hasData;
                row.PopUp.Items.AddRange(row.Entries.Select(e => e.FriendlyName));
                row.PopUp.ItemIcons.AddRange(row.Entries.Select(e => (IImage?)IconFor(e)));
            } finally {
                row.Pulling = false;
            }
            Pull(row);
        }

        private Bitmap IconFor(Entry entry) => IconBaker.GetOrBake(icons, entry.Icon, IconSize);

        private void Pull(Row row) {
            if (viewModel is null || row.Entries.Count == 0)
                return;
            string? stored = row.Get(viewModel);
            Entry chosen = row.Entries.FirstOrDefault(e => e.Name == stored) ?? row.Entries[0];
            row.Pulling = true;
            try {
                row.PopUp.SelectedItem = chosen.FriendlyName;
                row.PopUp.Icon = IconFor(chosen);
            } finally {
                row.Pulling = false;
            }
        }

        private void Push(Row row) {
            if (viewModel is null || row.PopUp.SelectedItem is not string text)
                return;
            int index = row.PopUp.Items.IndexOf(text);
            if (index < 0 || index >= row.Entries.Count)
                return;
            row.PopUp.Icon = IconFor(row.Entries[index]);
            row.Set(viewModel, index == 0 ? null : row.Entries[index].Name);
        }

        private void OnChanged(object? sender, PropertyChangedEventArgs e) {
            foreach (Row row in rows.Where(r => r.Property == e.PropertyName))
                Pull(row);
        }
    }
}
