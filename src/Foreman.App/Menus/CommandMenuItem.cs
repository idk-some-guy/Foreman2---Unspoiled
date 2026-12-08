using Avalonia.Controls;

namespace Foreman.App.Menus {
    public sealed class CommandMenuItem(MenuCommand id, string header, object? parameter = null) : NativeMenuItem(header) {
        public MenuCommand Id { get; } = id;
        public object? Parameter { get; } = parameter;
    }

    public enum LinkRoutingAction { Rounded, Orthogonal, ClearWaypoints }
}
