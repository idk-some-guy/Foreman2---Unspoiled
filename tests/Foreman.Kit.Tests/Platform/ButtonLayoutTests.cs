using Foreman.Kit.Platform;
using Foreman.Kit.Platform.Linux;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Foreman.Kit.Tests.Platform {
    public class ButtonLayoutTests {
        private sealed class FakePortal(object? value, bool throws = false) : IPortalSettings {
            public string? Namespace { get; private set; }
            public string? Key { get; private set; }

            public event Action<string, string, object?>? SettingChanged { add { } remove { } }

            public Task<object?> ReadOneAsync(string settingsNamespace, string key) {
                Namespace = settingsNamespace;
                Key = key;
                return throws ? throw new InvalidOperationException("no portal") : Task.FromResult(value);
            }
        }

        private static string Names(System.Collections.Generic.IEnumerable<WindowButtonKind> kinds) => string.Join(",", kinds);

        [Theory]
        [InlineData("appmenu:close", "", "Close")]
        [InlineData(":minimize,maximize,close", "", "Minimize,Maximize,Close")]
        [InlineData("close,minimize,maximize:", "Close,Minimize,Maximize", "")]
        [InlineData("icon,spacer,bogus:close", "", "Close")]
        [InlineData("", "", "Close")]
        [InlineData("close", "", "Close")]
        [InlineData(": close , minimize", "", "Close,Minimize")]
        [InlineData("close,close:", "Close", "")]
        [InlineData("close:close", "Close", "")]
        [InlineData("minimize,close:maximize,close", "Minimize,Close", "Maximize")]
        public void Parse(string value, string leading, string trailing) {
            ButtonLayout layout = ButtonLayout.Parse(value);
            Assert.Equal(leading, Names(layout.Leading));
            Assert.Equal(trailing, Names(layout.Trailing));
        }

        [Fact]
        public void ParseOfNullIsTheFallback() => Assert.Equal(ButtonLayout.Fallback, ButtonLayout.Parse(null));

        [Fact]
        public void FallbackIsCloseTrailing() {
            Assert.Empty(ButtonLayout.Fallback.Leading);
            Assert.Equal([WindowButtonKind.Close], ButtonLayout.Fallback.Trailing);
        }

        [Fact]
        public void ResolveFallsBackToVariableThenClose() {
            Assert.Equal(ButtonLayout.Parse(":minimize,close"), ButtonLayout.Resolve(null, k => k == "FOREMAN_BUTTON_LAYOUT" ? ":minimize,close" : null));
            Assert.Equal(ButtonLayout.Fallback, ButtonLayout.Resolve(null, _ => null));
        }

        [Fact]
        public void PortalValueBeatsTheVariable() =>
            Assert.Equal(ButtonLayout.Parse(":minimize,maximize,close"), ButtonLayout.Resolve(":minimize,maximize,close", _ => "close:"));

        [Fact]
        public void EqualLayoutsCompareEqual() {
            Assert.Equal(ButtonLayout.Parse("close:minimize"), ButtonLayout.Parse("close:minimize"));
            Assert.NotEqual(ButtonLayout.Parse("close:minimize"), ButtonLayout.Parse("minimize:close"));
            Assert.Equal(ButtonLayout.Parse("close:minimize").GetHashCode(), ButtonLayout.Parse("close:minimize").GetHashCode());
        }

        [Fact]
        public async Task ReadAsyncAsksThePortalForTheWindowManagerKey() {
            var portal = new FakePortal(":minimize,maximize,close");

            ButtonLayout layout = await ButtonLayout.ReadAsync(portal, _ => null);

            Assert.Equal("org.gnome.desktop.wm.preferences", portal.Namespace);
            Assert.Equal("button-layout", portal.Key);
            Assert.Equal(ButtonLayout.Parse(":minimize,maximize,close"), layout);
        }

        [Fact]
        public async Task ReadAsyncFallsBackWhenThePortalFailsOrIsAbsent() {
            Assert.Equal(ButtonLayout.Fallback, await ButtonLayout.ReadAsync(new FakePortal(null, throws: true), _ => null));
            Assert.Equal(ButtonLayout.Fallback, await ButtonLayout.ReadAsync(new FakePortal(42), _ => null));
            Assert.Equal(ButtonLayout.Parse("close:"), await ButtonLayout.ReadAsync(null, k => k == "FOREMAN_BUTTON_LAYOUT" ? "close:" : null));
        }

        [Fact]
        public void UseCurrentSwapsAndRestoresTheStartupValue() {
            using var host = Chrome.UseOverride(UiChrome.Gnome, hostIsMac: true);
            ButtonLayout before = ButtonLayout.Current;
            using (ButtonLayout.UseCurrent(ButtonLayout.Parse("close:"))) {
                Assert.Equal(ButtonLayout.Parse("close:"), ButtonLayout.Current);
            }
            Assert.Equal(before, ButtonLayout.Current);
        }

        [Fact]
        public async Task CurrentDoesNotWaitForThePortalAndRaisesChangedWhenItAnswers() {
            using var host = Chrome.UseOverride(UiChrome.Gnome, hostIsMac: false);
            var answer = new TaskCompletionSource<ButtonLayout>();
            using IDisposable reader = ButtonLayout.UseStartupReader(() => answer.Task);
            var changed = new TaskCompletionSource();
            void OnChanged() => changed.TrySetResult();
            ButtonLayout.CurrentChanged += OnChanged;
            try {
                Assert.Equal(ButtonLayout.Resolve(null, Environment.GetEnvironmentVariable), ButtonLayout.Current);
                Assert.False(changed.Task.IsCompleted);

                answer.SetResult(ButtonLayout.Parse("close:minimize"));
                await changed.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

                Assert.Equal(ButtonLayout.Parse("close:minimize"), ButtonLayout.Current);
            } finally {
                ButtonLayout.CurrentChanged -= OnChanged;
            }
        }

        [Fact]
        public async Task CurrentFallsBackWhenThePortalReadFails() {
            using var host = Chrome.UseOverride(UiChrome.Gnome, hostIsMac: false);
            var changed = new TaskCompletionSource();
            void OnChanged() => changed.TrySetResult();
            ButtonLayout.CurrentChanged += OnChanged;
            using IDisposable reader = ButtonLayout.UseStartupReader(() => Task.FromException<ButtonLayout>(new InvalidOperationException("no portal")));
            try {
                _ = ButtonLayout.Current;
                await changed.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

                Assert.Equal(ButtonLayout.Resolve(null, Environment.GetEnvironmentVariable), ButtonLayout.Current);
            } finally {
                ButtonLayout.CurrentChanged -= OnChanged;
            }
        }

        [Fact]
        public void CurrentOnAMacHostSkipsThePortalAndUsesTheVariableOrFallback() {
            using var host = Chrome.UseOverride(UiChrome.Gnome, hostIsMac: true);
            string? saved = Environment.GetEnvironmentVariable("FOREMAN_BUTTON_LAYOUT");
            try {
                Environment.SetEnvironmentVariable("FOREMAN_BUTTON_LAYOUT", null);
                Assert.Equal(ButtonLayout.Parse(":close"), ButtonLayout.Current);
                Environment.SetEnvironmentVariable("FOREMAN_BUTTON_LAYOUT", "close:minimize");
                Assert.Equal(ButtonLayout.Parse("close:minimize"), ButtonLayout.Current);
            } finally {
                Environment.SetEnvironmentVariable("FOREMAN_BUTTON_LAYOUT", saved);
            }
        }
    }
}
