using Avalonia.Headless.XUnit;
using Foreman.App.Menus;
using Foreman.App.Tests.support;
using Foreman.Kit.Platform;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests.Platform {
    public class MacMenuCommandMapTests {
        private static string[] Read(string file) =>
            [.. File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Platform", file)).ReplaceLineEndings("\n").Split('\n')
                .Select(l => l.TrimEnd()).Where(l => l.Length > 0)];

        private static string[] GoldenLines() => [.. Read("MacMenu.golden.txt").Select(l => l.TrimStart()).Where(l => l != "---")];

        private static (string Header, MenuCommand Command)[] MapLines() =>
            [.. Read("MacMenuCommands.golden.txt").Select(l => l.Split('|')).Select(p => (p[0], Enum.Parse<MenuCommand>(p[1])))];

        private static string GestureOf(string header) =>
            GoldenLines().Select(l => l.Split('|')).First(f => f[0] == header)[1];

        [Fact]
        public void EveryRecordedMacGestureHasACommand() {
            string[] gestured = [.. GoldenLines().Select(l => l.Split('|')).Where(f => f[1] != "-").Select(f => f[0])];
            Assert.Equal(gestured, MapLines().Select(m => m.Header).ToArray());
            Assert.Equal(38, MapLines().Length);
        }

        [AvaloniaFact]
        public void MacTableEqualsTheRecordedGestures() {
            foreach ((string header, MenuCommand command) in MapLines())
                Assert.Equal(GestureOf(header), MenuSnapshot.Gesture(Accelerators.For(command, UiChrome.Mac)[0]));
        }
    }
}
