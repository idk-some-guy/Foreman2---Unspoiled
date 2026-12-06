using Avalonia.Controls;
using System;
using System.Collections.Generic;

namespace Foreman.Kit.Composites {
    public sealed class NativeMenuPopup : IDisposable {
        private readonly List<IDisposable> subscriptions = [];

        private NativeMenuPopup(ContextMenu menu) => Menu = menu;

        public ContextMenu Menu { get; }

        public static NativeMenuPopup Show(NativeMenu source, Control anchor, PlacementMode placement, Action<NativeMenuItem>? submenuOpening = null) {
            var popup = new NativeMenuPopup(new ContextMenu { Placement = placement });
            foreach (NativeMenuItemBase item in source.Items)
                popup.Menu.Items.Add(NativeMenuItems.Convert(item, topLevel: false, popup.subscriptions, native => submenuOpening?.Invoke(native)));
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
