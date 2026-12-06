using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Foreman.Kit.Composites;
using Foreman.Kit.Platform;
using Foreman.Kit.Tests.support;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Foreman.Kit.Tests.Composites {
    public sealed class ButtonRowOrderTests {
        private static readonly ButtonRowRole[] All = [ButtonRowRole.Default, ButtonRowRole.Other, ButtonRowRole.Helper, ButtonRowRole.Cancel, ButtonRowRole.Destructive];

        [Theory]
        [InlineData(ButtonRowOrder.Mac, "Helper,Other,Destructive,Cancel,Default")]
        [InlineData(ButtonRowOrder.AffirmativeFirst, "Helper,Default,Destructive,Other,Cancel")]
        [InlineData(ButtonRowOrder.CancelFirst, "Helper,Other,Cancel,Destructive,Default")]
        public void Sequence(ButtonRowOrder order, string expected) =>
            Assert.Equal(expected, string.Join(",", ButtonRowPanel.Sequence(All, order).Select(i => All[i])));

        [Theory]
        [InlineData("Other,Other,Default", "0,1,2")]
        [InlineData("Default,Cancel,Destructive", "2,1,0")]
        [InlineData("Helper,Helper,Cancel", "1,2")]
        [InlineData("Default,Default,Cancel", "2,1")]
        [InlineData("Destructive,Default", "0,1")]
        [InlineData("Destructive,Cancel", "0,1")]
        [InlineData("Other,Helper,Other,Destructive,Cancel,Default", "1,0,2,3,4,5")]
        [InlineData("Cancel,Cancel,Destructive,Destructive", "3,1")]
        [InlineData("Cancel,Default,Other", "2,0,1")]
        [InlineData("Default", "0")]
        public void MacSequenceMatchesTheOriginalGroupingForLiteralRoleMixes(string mix, string expected) =>
            Assert.Equal(expected, string.Join(",", ButtonRowPanel.Sequence(Parse(mix), ButtonRowOrder.Mac)));

        [Fact]
        public void SequenceKeepsOthersInTheirGivenOrder() {
            ButtonRowRole[] roles = [ButtonRowRole.Other, ButtonRowRole.Default, ButtonRowRole.Other, ButtonRowRole.Cancel];
            Assert.Equal([1, 0, 2, 3], ButtonRowPanel.Sequence(roles, ButtonRowOrder.AffirmativeFirst));
            Assert.Equal([0, 2, 3, 1], ButtonRowPanel.Sequence(roles, ButtonRowOrder.CancelFirst));
            Assert.Equal([0, 2, 3, 1], ButtonRowPanel.Sequence(roles, ButtonRowOrder.Mac));
        }

        [Fact]
        public void KeysWithADestructiveVerb() {
            ButtonRowRole[] roles = [ButtonRowRole.Destructive, ButtonRowRole.Cancel];
            Assert.Equal((1, 1, (int?)null), ButtonRowPanel.Keys(roles, ButtonRowOrder.AffirmativeFirst));
            Assert.Equal(((int?)null, 1, 1), ButtonRowPanel.Keys(roles, ButtonRowOrder.CancelFirst));
        }

        [Fact]
        public void KeysWithADefaultVerbAreTheSameOnEveryDesktop() {
            ButtonRowRole[] roles = [ButtonRowRole.Cancel, ButtonRowRole.Default];
            foreach (ButtonRowOrder order in new[] { ButtonRowOrder.Mac, ButtonRowOrder.AffirmativeFirst, ButtonRowOrder.CancelFirst })
                Assert.Equal((1, 0, (int?)null), ButtonRowPanel.Keys(roles, order));
        }

        public static IEnumerable<object[]> EveryRoleMix() {
            for (int mask = 1; mask < 1 << All.Length; mask++)
                yield return [string.Join(",", All.Where((_, i) => (mask & (1 << i)) != 0))];
        }

        private static ButtonRowRole[] Parse(string mix) => [.. mix.Split(',').Select(System.Enum.Parse<ButtonRowRole>)];

        private static (int? Default, int? Cancel) LegacyMac(ButtonRowRole[] roles) {
            int? Find(ButtonRowRole role) => roles.Select((r, i) => (r, i)).Where(t => t.r == role).Select(t => (int?)t.i).FirstOrDefault();
            int? def = Find(ButtonRowRole.Default);
            int? destructive = Find(ButtonRowRole.Destructive);
            int? cancel = Find(ButtonRowRole.Cancel);
            int? effectiveDefault = def ?? (destructive is not null && cancel is not null ? cancel : roles.Length == 1 ? 0 : null);
            return (effectiveDefault, cancel ?? effectiveDefault);
        }

        [Theory]
        [MemberData(nameof(EveryRoleMix))]
        public void MacKeysEqualTheOriginalBehaviourForEveryRoleMix(string mix) {
            ButtonRowRole[] roles = Parse(mix);
            (int? def, int? cancel, int? focus) = ButtonRowPanel.Keys(roles, ButtonRowOrder.Mac);
            Assert.Equal(LegacyMac(roles), (def, cancel));
            Assert.Null(focus);
        }

        [Theory]
        [MemberData(nameof(EveryRoleMix))]
        public void ADestructiveButtonIsNeverTheDefault(string mix) {
            ButtonRowRole[] roles = Parse(mix);
            foreach (ButtonRowOrder order in new[] { ButtonRowOrder.Mac, ButtonRowOrder.AffirmativeFirst, ButtonRowOrder.CancelFirst }) {
                (int? def, _, _) = ButtonRowPanel.Keys(roles, order);
                if (def is { } index && roles.Length > 1)
                    Assert.NotEqual(ButtonRowRole.Destructive, roles[index]);
            }
        }

        private static Button Btn(string text, ButtonRowRole role) {
            Application.Current!.TryGetResource("Kit.Button", null, out object? theme);
            var button = new Button { Theme = (ControlTheme)theme!, Content = text };
            ButtonRow.SetRole(button, role);
            return button;
        }

        private static ButtonRow Shown(params Button[] buttons) {
            Application.Current!.TryGetResource("Kit.ButtonRow", null, out object? theme);
            var row = new ButtonRow { Theme = (ControlTheme)theme!, Width = 460 };
            foreach (Button button in buttons)
                row.Items.Add(button);
            var window = new Window { Width = 500, Height = 100, Content = row };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            return row;
        }

        private static string Visual(ButtonRow row) =>
            string.Join(",", row.Items.OfType<Button>().Where(b => b.IsVisible).OrderBy(b => b.Bounds.X).Select(b => (string)b.Content!));

        [AvaloniaTheory]
        [InlineData(UiChrome.Mac, true, "Show Log,Other,Discard,Cancel,Save")]
        [InlineData(UiChrome.Kde, false, "Show Log,Save,Discard,Other,Cancel")]
        [InlineData(UiChrome.Gnome, false, "Show Log,Other,Cancel,Discard,Save")]
        public void PanelArrangesPerChrome(UiChrome chrome, bool hostIsMac, string expected) {
            using var fixture = new KitFixture();
            using var _ = Chrome.UseOverride(chrome, hostIsMac);
            ButtonRow row = Shown(Btn("Save", ButtonRowRole.Default), Btn("Other", ButtonRowRole.Other), Btn("Show Log", ButtonRowRole.Helper), Btn("Cancel", ButtonRowRole.Cancel), Btn("Discard", ButtonRowRole.Destructive));
            Assert.Equal(expected, Visual(row));
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void AHiddenHelperDoesNotHideAVisibleOne(UiChrome chrome) {
            using var fixture = new KitFixture();
            using var _ = Chrome.UseOverride(chrome, hostIsMac: false);
            Button log = Btn("Show Log", ButtonRowRole.Helper);
            Button research = Btn("Show Research", ButtonRowRole.Helper);
            research.IsVisible = false;
            ButtonRow row = Shown(log, research, Btn("Cancel", ButtonRowRole.Cancel), Btn("Try Again", ButtonRowRole.Default));
            Assert.Equal(0, log.Bounds.X);
            Assert.True(log.Bounds.Width > 0);
        }

        [AvaloniaTheory]
        [InlineData(UiChrome.Kde)]
        [InlineData(UiChrome.Gnome)]
        public void ADestructiveButtonKeepsTheErrorFill(UiChrome chrome) {
            using var fixture = new KitFixture();
            using var _ = Chrome.UseOverride(chrome, hostIsMac: false);
            Button discard = Btn("Discard", ButtonRowRole.Destructive);
            Shown(discard, Btn("Cancel", ButtonRowRole.Cancel));
            Assert.Contains("destructive", discard.Classes);
            Assert.DoesNotContain("primary", discard.Classes);
        }

        [AvaloniaFact]
        public void KdeMakesCancelThePrimaryButtonUnderADestructiveVerbAndGnomeMakesNoneDefault() {
            using var fixture = new KitFixture();
            Button cancel;
            ButtonRow kde;
            using (Chrome.UseOverride(UiChrome.Kde, hostIsMac: false)) {
                cancel = Btn("Cancel", ButtonRowRole.Cancel);
                kde = Shown(Btn("Delete", ButtonRowRole.Destructive), cancel);
                Assert.True(cancel.IsDefault);
                Assert.Contains("primary", cancel.Classes);
            }
            using (Chrome.UseOverride(UiChrome.Gnome, hostIsMac: false)) {
                cancel = Btn("Cancel", ButtonRowRole.Cancel);
                ButtonRow gnome = Shown(Btn("Delete", ButtonRowRole.Destructive), cancel);
                Assert.False(cancel.IsDefault);
                Assert.DoesNotContain("primary", cancel.Classes);
                Assert.Null(gnome.ResolveDefaultButton());
                Assert.Same(cancel, gnome.ResolveInitialFocusButton());
            }
        }

        [AvaloniaFact]
        public void CtrlPeriodCancelsOffTheMacAndCtrlBackspaceDoesNothing() {
            using var fixture = new KitFixture();
            using var _ = Chrome.UseOverride(UiChrome.Kde, hostIsMac: false);
            Button cancel = Btn("Cancel", ButtonRowRole.Cancel);
            Button discard = Btn("Delete", ButtonRowRole.Destructive);
            ButtonRow row = Shown(discard, cancel);
            int cancels = 0, discards = 0;
            cancel.Click += (_, _) => cancels++;
            discard.Click += (_, _) => discards++;

            fixture.StateOf(row).KeyDown(Key.OemPeriod, KeyModifiers.Control);
            fixture.StateOf(row).KeyDown(Key.OemPeriod, KeyModifiers.Meta);
            fixture.StateOf(row).KeyDown(Key.Back, KeyModifiers.Control);
            fixture.StateOf(row).KeyDown(Key.Back, KeyModifiers.Meta);

            Assert.Equal(1, cancels);
            Assert.Equal(0, discards);
        }

        [AvaloniaFact]
        public void CommandBackspaceStillConfirmsTheDestructiveVerbOnTheMac() {
            using var fixture = new KitFixture();
            using var _ = Chrome.UseOverride(UiChrome.Mac, hostIsMac: true);
            Button discard = Btn("Delete", ButtonRowRole.Destructive);
            ButtonRow row = Shown(discard, Btn("Cancel", ButtonRowRole.Cancel));
            int hits = 0;
            discard.Click += (_, _) => hits++;
            fixture.StateOf(row).KeyDown(Key.Back, KeyModifiers.Meta);
            Assert.Equal(1, hits);
        }
    }
}
