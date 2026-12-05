using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.Mac.Kit.Composites;
using Foreman.Mac.Kit.Tests.support;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Foreman.Mac.Kit.Tests.Composites {
    public sealed class NoticeBlockTests {
        private static NoticeBlock NewBlock(NoticeTone tone, string text = "Uncommon quality can't be set here.") {
            Assert.True(Application.Current!.TryGetResource("Kit.NoticeBlock", null, out object? theme));
            return new NoticeBlock { Theme = Assert.IsType<ControlTheme>(theme), Tone = tone, Text = text };
        }

        private static void Show(KitFixture fixture, Control block) {
            fixture.Window.Content = block;
            Dispatcher.UIThread.RunJobs();
        }

        [AvaloniaTheory]
        [InlineData(NoticeTone.Warning, "Foreman.Color.WarningSoft", "Foreman.Color.Warning")]
        [InlineData(NoticeTone.Error, "Foreman.Color.ErrorSoft", "Foreman.Color.Error")]
        public void NoticeBlock_WarningAndErrorTones(NoticeTone tone, string background, string stroke) {
            using var fixture = new KitFixture();
            NoticeBlock block = NewBlock(tone);
            Show(fixture, block);

            Assert.Equal(((ISolidColorBrush)fixture.Brush(background)).Color, Assert.IsAssignableFrom<ISolidColorBrush>(block.Background).Color);
            Path glyph = block.GetVisualDescendants().OfType<Path>().Single();
            Assert.Equal(((ISolidColorBrush)fixture.Brush(stroke)).Color, Assert.IsAssignableFrom<ISolidColorBrush>(glyph.Stroke).Color);
            Assert.Equal(new CornerRadius(6), block.CornerRadius);
            Assert.Equal(new Thickness(6, 8), block.Padding);
            TextBlock text = block.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Classes.Contains("callout"));
            Assert.Equal("Uncommon quality can't be set here.", text.Text);
        }

        [AvaloniaFact]
        public void NoticeBlock_ToneChangeRestyles() {
            using var fixture = new KitFixture();
            NoticeBlock block = NewBlock(NoticeTone.Warning);
            Show(fixture, block);

            block.Tone = NoticeTone.Error;
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(((ISolidColorBrush)fixture.Brush("Foreman.Color.ErrorSoft")).Color, Assert.IsAssignableFrom<ISolidColorBrush>(block.Background).Color);
            Path glyph = block.GetVisualDescendants().OfType<Path>().Single();
            Assert.Equal(((ISolidColorBrush)fixture.Brush("Foreman.Color.Error")).Color, Assert.IsAssignableFrom<ISolidColorBrush>(glyph.Stroke).Color);
        }

        [AvaloniaFact]
        public void NoticeBlock_AnnouncesTheSettledText_WhenVisibilityIsSetBeforeText() {
            using var fixture = new KitFixture();
            var block = NewBlock(NoticeTone.Warning, "");
            block.IsVisible = false;
            Show(fixture, block);
            AutomationPeer peer = ControlAutomationPeer.CreatePeerForElement(block);
            var announced = new List<string?>();
            peer.PropertyChanged += (_, e) => { if (e.Property == AutomationElementIdentifiers.NameProperty) announced.Add(e.NewValue as string); };

            block.IsVisible = true;
            block.Text = "Settled sentence";
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(["Settled sentence"], announced);
        }

        [AvaloniaFact]
        public void NoticeBlock_EmptyText_OrHiddenAncestor_DoesNotAnnounce() {
            using var fixture = new KitFixture();
            var block = NewBlock(NoticeTone.Warning, "");
            var host = new StackPanel { IsVisible = false, Children = { block } };
            AutomationPeer peer = ControlAutomationPeer.CreatePeerForElement(block);
            var announced = new List<string?>();
            peer.PropertyChanged += (_, e) => { if (e.Property == AutomationElementIdentifiers.NameProperty) announced.Add(e.NewValue as string); };

            Show(fixture, host);
            block.Text = "Hidden";
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(announced);

            host.IsVisible = true;
            block.Text = "";
            block.IsVisible = false;
            block.IsVisible = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(announced);
        }

        [AvaloniaFact]
        public void NoticeBlock_Automation() {
            using var fixture = new KitFixture();
            NoticeBlock block = NewBlock(NoticeTone.Warning);
            AutomationPeer peer = ControlAutomationPeer.CreatePeerForElement(block);
            var announced = new List<AutomationPropertyChangedEventArgs>();
            peer.PropertyChanged += (_, e) => { if (e.Property == AutomationElementIdentifiers.NameProperty) announced.Add(e); };

            Assert.Equal("alert", peer.GetLocalizedControlType());
            Assert.Equal("Uncommon quality can't be set here.", peer.GetName());
            Assert.Equal(AutomationLiveSetting.Assertive, peer.GetLiveSetting());

            Show(fixture, block);
            Assert.Single(announced);
            Assert.Equal("Uncommon quality can't be set here.", announced[0].NewValue);

            block.Text = "Changed";
            block.Tone = NoticeTone.Error;
            Dispatcher.UIThread.RunJobs();
            Assert.Single(announced);
            Assert.Equal("Changed", peer.GetName());

            block.IsVisible = false;
            Dispatcher.UIThread.RunJobs();
            block.IsVisible = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(2, announced.Count);
            Assert.Equal("Changed", announced[1].NewValue);
        }
    }
}
