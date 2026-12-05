using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System;

namespace Foreman.Mac.Kit.Composites {
    public enum NoticeTone { Warning, Error }

    public class NoticeBlock : ContentControl {
        protected override Type StyleKeyOverride => typeof(NoticeBlock);

        public static readonly StyledProperty<NoticeTone> ToneProperty =
            AvaloniaProperty.Register<NoticeBlock, NoticeTone>(nameof(Tone));

        public static readonly StyledProperty<string?> TextProperty =
            AvaloniaProperty.Register<NoticeBlock, string?>(nameof(Text));

        static NoticeBlock() {
            ToneProperty.Changed.AddClassHandler<NoticeBlock>((block, _) => block.ApplyTone());
            IsVisibleProperty.Changed.AddClassHandler<NoticeBlock>((block, e) => {
                if (e.NewValue is true && block.IsAttachedToVisualTree())
                    block.ScheduleAnnounce();
            });
        }

        private bool announcePending;

        public NoticeBlock() => ApplyTone();

        public NoticeTone Tone {
            get => GetValue(ToneProperty);
            set => SetValue(ToneProperty, value);
        }

        public string? Text {
            get => GetValue(TextProperty);
            set => SetValue(TextProperty, value);
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
            base.OnAttachedToVisualTree(e);
            if (IsVisible)
                ScheduleAnnounce();
        }

        private void ScheduleAnnounce() {
            if (announcePending)
                return;
            announcePending = true;
            Dispatcher.UIThread.Post(() => {
                announcePending = false;
                if (IsEffectivelyVisible && !string.IsNullOrEmpty(Text))
                    Announce();
            }, DispatcherPriority.Background);
        }

        private void ApplyTone() => PseudoClasses.Set(":error", Tone == NoticeTone.Error);

        private void Announce() =>
            ControlAutomationPeer.CreatePeerForElement(this).RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, null, Text ?? "");

        protected override AutomationPeer OnCreateAutomationPeer() => new NoticeBlockAutomationPeer(this);

        private sealed class NoticeBlockAutomationPeer(NoticeBlock owner) : ControlAutomationPeer(owner) {
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
            protected override string GetLocalizedControlTypeCore() => "alert";
            protected override string? GetNameCore() => owner.Text ?? "";
            protected override AutomationLiveSetting GetLiveSettingCore() => AutomationLiveSetting.Assertive;
        }
    }
}
