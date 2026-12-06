using Avalonia.Controls;
using System;
using System.Collections.Generic;

namespace Foreman.Kit.Composites {
    public sealed class NativeMenuPopup : IDisposable {
        private readonly List<IDisposable> subscriptions = [];

        private NativeMenuPopup(ContextMenu menu, Control anchor) {
            Menu = menu;
            Anchor = anchor;
        }

        public ContextMenu Menu { get; }

        public Control Anchor { get; }

        public static NativeMenuPopup Show(NativeMenu source, Control anchor, PlacementMode placement, Action<NativeMenuItem>? submenuOpening = null, Action<ContextMenu>? configure = null) {
            var popup = new NativeMenuPopup(new ContextMenu { Placement = placement }, anchor);
            foreach (NativeMenuItemBase item in source.Items)
                popup.Menu.Items.Add(NativeMenuItems.Convert(item, topLevel: false, popup.subscriptions, native => submenuOpening?.Invoke(native)));
            configure?.Invoke(popup.Menu);
            popup.Menu.Closed += (_, _) => popup.Dispose();
            popup.Menu.Open(anchor);
            return popup;
        }

        public void Dispose() {
            foreach (IDisposable subscription in subscriptions)
                subscription.Dispose();
            subscriptions.Clear();
        }
    }
}
