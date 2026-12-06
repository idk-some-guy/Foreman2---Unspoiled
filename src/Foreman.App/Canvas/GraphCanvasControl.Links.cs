using Avalonia.Controls;
using Avalonia.Input;
using System;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.App.Canvas.Elements;
using Foreman.Models;
using Foreman.Models.Nodes;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;

namespace Foreman.App.Canvas {
    public sealed partial class GraphCanvasControl {
        private static LinkElement? LinkOf(GraphElement? element) => element switch {
            LinkElement link => link,
            WaypointElement waypoint => waypoint.Link,
            _ => null,
        };

        private bool TryPressLink(GraphElement? clicked, PointerPressedEventArgs e, PointerPointProperties properties, Point graphPoint) {
            if (!properties.IsLeftButtonPressed || LinkOf(clicked) is not LinkElement link)
                return false;

            linkBodyPressed = false;
            var waypoint = clicked as WaypointElement;
            if (e.ClickCount == 2) {
                if (waypoint is not null)
                    Viewer.RemoveWaypoint(link, waypoint.Index);
                else
                    Viewer.AddWaypoint(link, graphPoint);
                ResetPointerDragState();
                InvalidateVisual();
                e.Handled = true;
                return true;
            }

            bool additive = e.KeyModifiers.HasFlag(KeyModifiers.Shift) || ModifierFor(e.KeyModifiers) == SelectionModifier.Add;
            Viewer.SelectLink(link, additive);
            if (waypoint is not null) {
                Viewer.SelectWaypoint(link, waypoint.Index);
                MouseDownElement = waypoint;
            } else {
                link.SelectedWaypointIndex = -1;
                MouseDownElement = null;
                linkBodyPressed = true;
            }

            e.Pointer.Capture(this);
            InvalidateVisual();
            e.Handled = true;
            return true;
        }

        private void UpdateLinkHover(Point graphPoint, BaseNodeElement? hoveredNode) {
            LinkElement? hovered = null;
            if (MouseDownElement is WaypointElement draggedWaypoint)
                hovered = draggedWaypoint.Link;
            else if (hoveredNode is null && DraggedLink is null && CurrentDragOperation == DragOperation.None)
                hovered = Viewer.LinkTargetAt(graphPoint)?.Link;

            if (Viewer.SetHoveredLink(hovered))
                InvalidateVisual();
        }

        internal void CreateLinkConfirmingCargo(NodeId supplier, NodeId consumer, ItemQualityPair item) {
            if (Viewer.Session.TryGetDomainNode(consumer, out BaseNode? node) && node is RocketSiloNode { HasCargo: false } silo
                && silo.OutputLinks.Count > 0 && silo.CanTakeInput(item) && !silo.Inputs.Contains(item)) {
                _ = LoadCargoAsync(silo, supplier, consumer, item);
                return;
            }
            Viewer.Session.Editor.CreateLink(supplier, consumer, item);
        }

        private async Task LoadCargoAsync(RocketSiloNode silo, NodeId supplier, NodeId consumer, ItemQualityPair item) {
            if (!await ConfirmLoadCargo(silo).ConfigureAwait(true))
                return;
            if (Viewer.NodeElementDictionary.ContainsKey(supplier) && Viewer.NodeElementDictionary.ContainsKey(consumer))
                Viewer.Session.Editor.CreateLink(supplier, consumer, item);
            Viewer.Graph.UpdateNodeValues();
            RequestRedraw();
        }

        internal async Task<bool> ConfirmLoadCargo(RocketSiloNode silo) {
            List<LinkElement> parts = [.. Viewer.LinkElementDictionary.Values.Where(link => Viewer.Session.TryGetDomainNode(link.ViewModel.SupplierId, out BaseNode? supplier) && ReferenceEquals(supplier, silo))];
            if (parts.Count == 0)
                return true;
            if (TopLevel.GetTopLevel(this) is not Window owner)
                return false;
            string item = parts[0].ViewModel.Item.FriendlyName ?? "";
            string text = parts.Count == 1
                ? $"A silo with cargo uses its rocket parts itself, so the link from {item} to “{Viewer.NodeElementDictionary[parts[0].ViewModel.ConsumerId].NodeName}” is deleted."
                : $"A silo with cargo uses its rocket parts itself, so the {parts.Count} links from {item} are deleted.";
            if (!await Dialogs.ShowConfirmAsync(owner, "Load cargo into this silo?", text, "Load _Cargo").ConfigureAwait(true))
                return false;
            foreach (LinkElement part in parts)
                Viewer.Session.Editor.DeleteLink(part.ViewModel.Id);
            Viewer.Graph.UpdateNodeValues();
            return true;
        }

        internal event EventHandler<LinkElement>? LinkInspectorRequested;
        internal event EventHandler<LinkElement>? LinkInspectorFocusRequested;

        internal void ShowLink(Foreman.Graph.LinkId id) {
            if (!Viewer.LinkElementDictionary.TryGetValue(id, out LinkElement? link))
                return;
            Viewer.SelectLink(link, additive: false);
            PanIntoView(link.CalculatedBounds, FindPanMargin);
            linkToRestore = link;
            linkOwnerToRestore = null;
            RequestRedraw();
        }

        internal void InvokeLink(LinkElement link) {
            if (!Viewer.SelectedLinks.Contains(link))
                Viewer.SelectLink(link, additive: false);
            linkToRestore = link;
            linkOwnerToRestore = linkOwner;
            LinkInspectorFocusRequested?.Invoke(this, link);
        }

        private void RequestLinkInspector(LinkElement link) {
            if (!Viewer.SelectedLinks.Contains(link))
                Viewer.SelectLink(link, additive: false);
            LinkInspectorRequested?.Invoke(this, link);
        }

        internal List<MenuEntry> BuildLinkMenu(LinkElement link, Point graphPoint) {
            IReadOnlyCollection<LinkElement> targets = Viewer.SelectedLinks.Contains(link) ? Viewer.SelectedLinks : new[] { link };
            bool anyWaypoints = targets.Any(l => l.ViewModel.Waypoints.Count > 0);
            return [
                MenuEntry.Radio("Rounded", targets.All(l => l.ViewModel.Routing == LinkRouting.Rounded), () => Viewer.SetSelectedLinksRouting(LinkRouting.Rounded)),
                MenuEntry.Radio("Orthogonal", targets.All(l => l.ViewModel.Routing == LinkRouting.Orthogonal), () => Viewer.SetSelectedLinksRouting(LinkRouting.Orthogonal)),
                MenuEntry.Divider,
                MenuEntry.Item("Add Waypoint", () => Viewer.AddWaypoint(link, graphPoint)),
                MenuEntry.Item("Clear Waypoints", Viewer.ClearSelectedWaypoints, anyWaypoints),
                MenuEntry.Divider,
                MenuEntry.Item("Delete Link", Viewer.DeleteSelectedLinks),
                MenuEntry.Divider,
                MenuEntry.Item("Show Inspector", () => RequestLinkInspector(link)),
            ];
        }
    }
}
