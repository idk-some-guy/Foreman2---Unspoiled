using Avalonia;
using Avalonia.Controls;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.Kit.Composites {
    public sealed class ButtonRowPanel : Panel {
        private double gap = 8;
        private double minButtonWidth = 64;
        private readonly List<IDisposable> tokenSubs = [];

        private bool IsCentered => (TemplatedParent as ButtonRow)?.IsCentered ?? false;

        public static IReadOnlyList<int> Sequence(IReadOnlyList<ButtonRowRole> roles, ButtonRowOrder order) {
            int? helper = null;
            var others = new List<int>();
            var byRole = new Dictionary<ButtonRowRole, int>();
            for (int i = 0; i < roles.Count; i++) {
                if (roles[i] == ButtonRowRole.Helper)
                    helper = i;
                else if (roles[i] == ButtonRowRole.Other)
                    others.Add(i);
                else
                    byRole[roles[i]] = i;
            }
            IEnumerable<int> Of(params ButtonRowRole[] wanted) => wanted.Where(byRole.ContainsKey).Select(r => byRole[r]);
            IEnumerable<int> cluster = order switch {
                ButtonRowOrder.AffirmativeFirst => [.. Of(ButtonRowRole.Default, ButtonRowRole.Destructive), .. others, .. Of(ButtonRowRole.Cancel)],
                ButtonRowOrder.CancelFirst => [.. others, .. Of(ButtonRowRole.Cancel, ButtonRowRole.Destructive, ButtonRowRole.Default)],
                _ => [.. others, .. Of(ButtonRowRole.Destructive, ButtonRowRole.Cancel, ButtonRowRole.Default)],
            };
            return [.. helper is { } leading ? [leading] : Array.Empty<int>(), .. cluster];
        }

        public static (int? Default, int? Cancel, int? InitialFocus) Keys(IReadOnlyList<ButtonRowRole> roles, ButtonRowOrder order) {
            int? Find(ButtonRowRole role) {
                for (int i = 0; i < roles.Count; i++)
                    if (roles[i] == role)
                        return i;
                return null;
            }
            int? defaultRole = Find(ButtonRowRole.Default);
            int? destructive = Find(ButtonRowRole.Destructive);
            int? cancel = Find(ButtonRowRole.Cancel);
            int? effective = defaultRole;
            int? focus = null;
            if (defaultRole is null && destructive is not null && cancel is not null) {
                if (order == ButtonRowOrder.CancelFirst)
                    focus = cancel;
                else
                    effective = cancel;
            } else if (defaultRole is null && roles.Count == 1) {
                effective = 0;
            }
            return (effective, cancel ?? effective, focus);
        }

        private static ButtonRowRole RoleOf(Control c) => c is Button b ? ButtonRow.GetRole(b) : ButtonRowRole.Other;

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
            base.OnAttachedToVisualTree(e);
            Unsubscribe();
            tokenSubs.Add(this.GetResourceObservable("Foreman.Space.Space2").Subscribe(new ResourceSinks.DoubleSink(v => {
                gap = v;
                InvalidateMeasure();
            }, gap)));
            tokenSubs.Add(this.GetResourceObservable("Foreman.Metrics.ButtonMinWidth").Subscribe(new ResourceSinks.DoubleSink(v => {
                minButtonWidth = v;
                InvalidateMeasure();
            }, minButtonWidth)));
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) {
            base.OnDetachedFromVisualTree(e);
            Unsubscribe();
        }

        private void Unsubscribe() {
            foreach (IDisposable sub in tokenSubs)
                sub.Dispose();
            tokenSubs.Clear();
        }

        private bool IsFilled => (TemplatedParent as ButtonRow)?.IsFilled ?? false;

        private List<Control> Sequenced() {
            ButtonRowOrder order = ((TemplatedParent as ButtonRow)?.RowChrome ?? Chrome.Current).ButtonOrder();
            Control[] children = order == ButtonRowOrder.Mac ? [.. Children] : [.. Children.Where(c => c.IsVisible)];
            return [.. Sequence([.. children.Select(RoleOf)], order).Select(i => children[i])];
        }

        private (Control? Helper, List<Control> Cluster) Groups() {
            List<Control> sequence = Sequenced();
            if (sequence.Count > 0 && RoleOf(sequence[0]) == ButtonRowRole.Helper)
                return (sequence[0], sequence[1..]);
            return (null, sequence);
        }

        protected override Size MeasureOverride(Size availableSize) {
            foreach (Control child in Children) {
                if (child is Button button)
                    button.MinWidth = minButtonWidth;
                child.Measure(Size.Infinity);
            }

            double avail = availableSize.Width;
            double rowHeight = Children.Count == 0 ? 0 : Children.Max(c => c.DesiredSize.Height);

            if (IsFilled) {
                List<Control> filled = Sequenced();
                bool sideBySide = FitsSideBySide(filled, avail);
                double filledHeight = sideBySide || filled.Count == 0 ? rowHeight : (filled.Count * rowHeight) + ((filled.Count - 1) * gap);
                return new Size(double.IsInfinity(avail) ? FilledWidth(filled) * filled.Count + (gap * Math.Max(0, filled.Count - 1)) : avail, filledHeight);
            }

            (Control? helper, List<Control> cluster) = Groups();
            double clusterWidth = LineWidth(cluster, gap);
            double helperWidth = helper?.DesiredSize.Width ?? 0;
            double combined = helperWidth + (helper is not null && cluster.Count > 0 ? gap : 0) + clusterWidth;

            if (double.IsInfinity(avail) || combined <= avail)
                return new Size(double.IsInfinity(avail) ? combined : avail, rowHeight);

            List<List<Control>> lines = WrapCluster(cluster, avail, gap);
            double height = (helper is not null ? rowHeight + gap : 0) + (lines.Count * rowHeight) + (Math.Max(0, lines.Count - 1) * gap);
            return new Size(avail, height);
        }

        protected override Size ArrangeOverride(Size finalSize) {
            double rowHeight = Children.Count == 0 ? 0 : Children.Max(c => c.DesiredSize.Height);
            if (IsFilled)
                return ArrangeFilled(finalSize, rowHeight);
            bool centered = IsCentered;

            (Control? h, List<Control> clu) = Groups();
            double clusterWidth = LineWidth(clu, gap);
            double helperWidth = h?.DesiredSize.Width ?? 0;
            double combined = helperWidth + (h is not null && clu.Count > 0 ? gap : 0) + clusterWidth;

            if (combined <= finalSize.Width) {
                double y = (finalSize.Height - rowHeight) / 2;
                if (centered) {
                    List<Control> all = h is not null ? [h, .. clu] : clu;
                    ArrangeCentered(all, finalSize.Width, y, rowHeight, gap);
                } else {
                    if (h is not null)
                        h.Arrange(new Rect(0, y, h.DesiredSize.Width, rowHeight));
                    ArrangeTrailing(clu, finalSize.Width, y, rowHeight, gap);
                }
                return finalSize;
            }

            double top = 0;
            if (h is not null) {
                if (centered)
                    ArrangeCentered([h], finalSize.Width, top, rowHeight, gap);
                else
                    h.Arrange(new Rect(0, top, h.DesiredSize.Width, rowHeight));
                top = rowHeight + gap;
            }
            foreach (List<Control> line in WrapCluster(clu, finalSize.Width, gap)) {
                if (centered)
                    ArrangeCentered(line, finalSize.Width, top, rowHeight, gap);
                else
                    ArrangeTrailing(line, finalSize.Width, top, rowHeight, gap);
                top += rowHeight + gap;
            }
            return finalSize;
        }

        private static double FilledWidth(List<Control> line) => line.Count == 0 ? 0 : line.Max(c => c.DesiredSize.Width);

        private bool FitsSideBySide(List<Control> line, double avail) =>
            double.IsInfinity(avail) || line.Count == 0 || (minButtonWidth * line.Count) + (gap * (line.Count - 1)) <= avail;

        private Size ArrangeFilled(Size finalSize, double rowHeight) {
            List<Control> line = Sequenced();
            if (line.Count == 0)
                return finalSize;
            if (FitsSideBySide(line, finalSize.Width)) {
                double each = (finalSize.Width - (gap * (line.Count - 1))) / line.Count;
                for (int i = 0; i < line.Count; i++)
                    line[i].Arrange(new Rect(i * (each + gap), 0, each, rowHeight));
            } else {
                for (int i = 0; i < line.Count; i++)
                    line[line.Count - 1 - i].Arrange(new Rect(0, i * (rowHeight + gap), finalSize.Width, rowHeight));
            }
            return finalSize;
        }

        private static void ArrangeTrailing(List<Control> line, double totalWidth, double y, double rowHeight, double gap) {
            double x = Math.Max(0, totalWidth - LineWidth(line, gap));
            foreach (Control c in line) {
                c.Arrange(new Rect(x, y, c.DesiredSize.Width, rowHeight));
                x += c.DesiredSize.Width + gap;
            }
        }

        private static void ArrangeCentered(List<Control> line, double totalWidth, double y, double rowHeight, double gap) {
            double x = Math.Max(0, (totalWidth - LineWidth(line, gap)) / 2);
            foreach (Control c in line) {
                c.Arrange(new Rect(x, y, c.DesiredSize.Width, rowHeight));
                x += c.DesiredSize.Width + gap;
            }
        }

        private static double LineWidth(List<Control> line, double gap) =>
            line.Count == 0 ? 0 : line.Sum(c => c.DesiredSize.Width) + (gap * (line.Count - 1));

        private static List<List<Control>> WrapCluster(List<Control> cluster, double maxWidth, double gap) {
            var lines = new List<List<Control>>();
            var current = new List<Control>();
            double currentWidth = 0;
            for (int i = cluster.Count - 1; i >= 0; i--) {
                Control c = cluster[i];
                double add = current.Count == 0 ? c.DesiredSize.Width : c.DesiredSize.Width + gap;
                if (current.Count > 0 && currentWidth + add > maxWidth) {
                    lines.Add(current);
                    current = [];
                    add = c.DesiredSize.Width;
                    currentWidth = 0;
                }
                current.Insert(0, c);
                currentWidth += add;
            }
            if (current.Count > 0)
                lines.Add(current);
            lines.Reverse();
            return lines;
        }
    }
}
