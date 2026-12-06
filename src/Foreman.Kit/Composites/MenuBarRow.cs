using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using System;
using System.Collections.Generic;

namespace Foreman.Kit.Composites {
    public sealed class MenuBarRow : TemplatedControl {
        protected override Type StyleKeyOverride => typeof(MenuBarRow);

        public static readonly StyledProperty<NativeMenu?> MenuProperty =
            AvaloniaProperty.Register<MenuBarRow, NativeMenu?>(nameof(Menu));

        public static readonly StyledProperty<bool> IsExportedProperty =
            AvaloniaProperty.Register<MenuBarRow, bool>(nameof(IsExported));

        static MenuBarRow() {
            MenuProperty.Changed.AddClassHandler<MenuBarRow>((row, _) => row.Rebuild());
            IsExportedProperty.Changed.AddClassHandler<MenuBarRow>((row, e) => row.SetCurrentValue(IsVisibleProperty, e.NewValue is not true));
        }

        private Avalonia.Controls.Menu? host;
        private readonly List<IDisposable> subscriptions = [];

        public NativeMenu? Menu {
            get => GetValue(MenuProperty);
            set => SetValue(MenuProperty, value);
        }

        public bool IsExported {
            get => GetValue(IsExportedProperty);
            set => SetValue(IsExportedProperty, value);
        }

        public event EventHandler<NativeMenuItem>? SubmenuOpening;

        public void OpenFirstMenu() {
            if (host?.Items.Count > 0 && host.Items[0] is MenuItem first)
                first.Open();
        }

        protected override void OnApplyTemplate(TemplateAppliedEventArgs e) {
            base.OnApplyTemplate(e);
            host = e.NameScope.Find<Avalonia.Controls.Menu>("PART_Menu");
            Rebuild();
        }

        private void Rebuild() {
            foreach (IDisposable subscription in subscriptions)
                subscription.Dispose();
            subscriptions.Clear();
            if (host is null)
                return;
            host.Items.Clear();
            if (Menu is null)
                return;
            foreach (NativeMenuItemBase item in Menu.Items)
                host.Items.Add(NativeMenuItems.Convert(item, topLevel: true, subscriptions, native => SubmenuOpening?.Invoke(this, native)));
        }
    }
}
