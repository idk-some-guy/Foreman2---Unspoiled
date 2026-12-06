using Foreman.App.Menus;
using System;
using System.Collections.Generic;
using System.Windows.Input;

namespace Foreman.App.Tests.Platform {
    internal sealed class StubCommand(MenuCommand id) : ICommand {
        public MenuCommand Id { get; } = id;
        public int Executed { get; private set; }

        public event EventHandler? CanExecuteChanged { add { } remove { } }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => Executed++;
    }

    internal static class StubCommands {
        private static readonly Dictionary<MenuCommand, StubCommand> Cache = [];

        public static StubCommand For(MenuCommand command) {
            if (!Cache.TryGetValue(command, out StubCommand? stub))
                Cache[command] = stub = new StubCommand(command);
            return stub;
        }

        public static ICommand? Resolve(MenuCommand command) => For(command);
    }
}
